using backend.Dto.Order;
using backend.Enums;
using backend.Exceptions;
using backend.Model;
using backend.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace backend.Tests.Data;

/// <summary>買賣完整流程：結帳 → 賣家接受 / 拒絕 → 出貨 → 買家確認，含狀態、通知、聯絡方式授權、權限。</summary>
public class TradeFlowTests
{
    private sealed class World : IDisposable
    {
        public TestDb Db { get; } = new();
        public AppUser Seller, Buyer;
        public UserBook Book;
        public Guid OrderId, ItemId;

        public World(int books = 1)
        {
            Seller = Db.AddUser(); Buyer = Db.AddUser();
            Book = Db.AddUserBook(Seller);
        }

        public async Task CheckoutAsync(params UserBook[] books)
        {
            books = books.Length == 0 ? [Book] : books;
            using var s = new Services(Db);
            foreach (var b in books) await s.Cart.AddItemToCartByIdAsync(s.User(Buyer), b.Id);
            var order = await s.Cart.CreateOrderAsync(s.User(Buyer), new CheckoutCartDto
            {
                BookMethodsPair = books.ToDictionary(b => b.Id,
                    _ => new Methods { PaymentMethod = PayMethod.Cash, DeliveryMethod = DeliveryMethod.FaceToFace }),
            });
            OrderId = order.OrderId;
            ItemId = order.OrderItems.First().Id;
        }

        public OrderItemStatus ItemStatus(Guid? id = null)
        {
            using var ctx = Db.NewContext();
            var key = id ?? ItemId;
            return ctx.OrderItems.AsNoTracking().Where(i => i.Id == key).Select(i => i.OrderItemStatus).Single();
        }

        public OrderStatus OrderStatusNow()
        {
            using var ctx = Db.NewContext();
            return ctx.Orders.AsNoTracking().Where(o => o.Id == OrderId).Select(o => o.OrderStatus).Single();
        }

        public void Dispose() => Db.Dispose();
    }

    [Theory]
    [InlineData("  請週末面交  ", "請週末面交")]
    [InlineData("   ", "")]
    [InlineData(null, "")]
    public async Task Note_is_trimmed_and_saved_with_the_order(string? note, string expected)
    {
        using var w = new World();
        using (var s = new Services(w.Db))
        {
            await s.Cart.AddItemToCartByIdAsync(s.User(w.Buyer), w.Book.Id);
            await s.Cart.CreateOrderAsync(s.User(w.Buyer), new CheckoutCartDto
            {
                BookMethodsPair = new() { [w.Book.Id] = new Methods { PaymentMethod = PayMethod.Cash, DeliveryMethod = DeliveryMethod.FaceToFace } },
                Note = note,
            });
        }
        using var ctx = w.Db.NewContext();
        Assert.Equal(expected, ctx.Orders.AsNoTracking().Single().Note);
    }

    [Fact]
    public async Task Happy_path_from_checkout_to_completed_order()
    {
        using var w = new World();
        await w.CheckoutAsync();

        using (var s = new Services(w.Db))
        {
            var accepted = await s.Sales.AcceptSaleItemByIdAsync(s.User(w.Seller), w.ItemId);
            Assert.Equal(OrderItemStatus.Accepted, accepted!.OrderItemStatus);
        }
        Assert.Equal(UserBookStatus.InProgress, w.Db.StatusOf(w.Book.Id));
        Assert.Single(w.Db.NotificationsFor(w.Buyer, NotificationType.OrderAccepted));

        using (var s = new Services(w.Db))
            await s.Sales.CompleteSaleItemByIdAsync(s.User(w.Seller), w.ItemId);
        Assert.Equal(OrderItemStatus.SellerSent, w.ItemStatus());
        Assert.Single(w.Db.NotificationsFor(w.Buyer, NotificationType.OrderCompletedBySeller));

        using (var s = new Services(w.Db))
            await s.Orders.CompleteOrderItemByIdAsync(s.User(w.Buyer), w.ItemId);
        Assert.Equal(OrderItemStatus.Completed, w.ItemStatus());
        Assert.Equal(UserBookStatus.Completed, w.Db.StatusOf(w.Book.Id));
        Assert.Equal(OrderStatus.Completed, w.OrderStatusNow());
        Assert.Single(w.Db.NotificationsFor(w.Seller, NotificationType.OrderCompletedByBuyer));
    }

    [Fact]
    public async Task Order_stays_open_until_every_item_is_finished()
    {
        using var w = new World();
        var second = w.Db.AddUserBook(w.Seller);
        await w.CheckoutAsync(w.Book, second);
        var items = LoadItems(w);

        await FinishAsync(w, items[0]);
        Assert.Equal(OrderStatus.PendingSellerConfirm, w.OrderStatusNow());

        await FinishAsync(w, items[1]);
        Assert.Equal(OrderStatus.Completed, w.OrderStatusNow());
    }

    [Fact]
    public async Task Accepting_creates_a_single_permanent_contact_grant_for_the_pair()
    {
        using var w = new World();
        var second = w.Db.AddUserBook(w.Seller);
        await w.CheckoutAsync(w.Book, second);
        var items = LoadItems(w);

        foreach (var id in items)
        {
            using var s = new Services(w.Db);
            await s.Sales.AcceptSaleItemByIdAsync(s.User(w.Seller), id);
        }

        using var ctx = w.Db.NewContext();
        var grant = await ctx.ContactGrants.AsNoTracking().SingleAsync();   // 兩次接受仍只有一列
        var (a, b) = ContactGrant.Order(w.Seller.Id, w.Buyer.Id);
        Assert.Equal((a, b), (grant.UserAId, grant.UserBId));
    }

    [Fact]
    public async Task Buying_or_rejecting_does_not_create_a_contact_grant()
    {
        using var w = new World();
        await w.CheckoutAsync();
        using (var ctx = w.Db.NewContext()) Assert.Empty(ctx.ContactGrants);   // 只是結帳

        using var s = new Services(w.Db);
        await s.Sales.RejectSaleItemByIdAsync(s.User(w.Seller), w.ItemId);
        using var ctx2 = w.Db.NewContext();
        Assert.Empty(ctx2.ContactGrants);
    }

    [Fact]
    public async Task Contact_grant_survives_a_later_cancellation_of_the_order()
    {
        using var w = new World();
        var second = w.Db.AddUserBook(w.Seller);
        await w.CheckoutAsync(w.Book, second);
        var items = LoadItems(w);
        using (var s = new Services(w.Db)) await s.Sales.AcceptSaleItemByIdAsync(s.User(w.Seller), items[0]);
        using (var s = new Services(w.Db)) await s.Sales.RejectSaleItemByIdAsync(s.User(w.Seller), items[1]);

        using var ctx = w.Db.NewContext();
        Assert.Equal(1, await ctx.ContactGrants.CountAsync());
    }

    [Fact]
    public async Task Rejecting_puts_the_book_back_and_notifies_the_buyer()
    {
        using var w = new World();
        await w.CheckoutAsync();

        using var s = new Services(w.Db);
        var rejected = await s.Sales.RejectSaleItemByIdAsync(s.User(w.Seller), w.ItemId);

        Assert.Equal(OrderItemStatus.Rejected, rejected!.OrderItemStatus);
        Assert.Equal(UserBookStatus.Listed, w.Db.StatusOf(w.Book.Id));
        Assert.Equal(OrderStatus.Canceled, w.OrderStatusNow());   // 唯一的項目被拒絕 → 訂單取消
        Assert.Single(w.Db.NotificationsFor(w.Buyer, NotificationType.OrderRejected));
    }

    [Fact]
    public async Task Rejecting_hands_the_book_to_the_first_person_in_the_queue()
    {
        using var w = new World();
        var waiter = w.Db.AddUser();
        await w.CheckoutAsync();
        CartTests.SeedWaiter(w.Db, w.Book, waiter);

        using var s = new Services(w.Db);
        await s.Sales.RejectSaleItemByIdAsync(s.User(w.Seller), w.ItemId);

        Assert.Equal(UserBookStatus.Reserved, w.Db.StatusOf(w.Book.Id));  // 已進入遞補者的購物車
        using var ctx = w.Db.NewContext();
        Assert.Equal(waiter.Id, (await ctx.CartItems.Include(c => c.Cart).SingleAsync()).Cart!.UserId);
        Assert.Single(w.Db.NotificationsFor(waiter, NotificationType.WaitlistAccepted));
    }

    [Fact]
    public async Task Mixed_outcome_order_is_completed_when_nothing_is_pending()
    {
        using var w = new World();
        var second = w.Db.AddUserBook(w.Seller);
        await w.CheckoutAsync(w.Book, second);
        var items = LoadItems(w);

        await FinishAsync(w, items[0]);
        using var s = new Services(w.Db);
        await s.Sales.RejectSaleItemByIdAsync(s.User(w.Seller), items[1]);

        Assert.Equal(OrderStatus.Completed, w.OrderStatusNow());
    }

    [Fact]
    public async Task Seller_actions_cannot_be_repeated()
    {
        using var w = new World();
        await w.CheckoutAsync();
        using (var s = new Services(w.Db)) await s.Sales.AcceptSaleItemByIdAsync(s.User(w.Seller), w.ItemId);

        using var again = new Services(w.Db);
        var ex = await Assert.ThrowsAsync<ConflictException>(() => again.Sales.AcceptSaleItemByIdAsync(again.User(w.Seller), w.ItemId));
        Assert.Equal(ErrorCodes.OrderItemInvalidStatus, ex.Code);

        // 已接受的不能再拒絕
        using var reject = new Services(w.Db);
        await Assert.ThrowsAsync<ConflictException>(() => reject.Sales.RejectSaleItemByIdAsync(reject.User(w.Seller), w.ItemId));
    }

    [Fact]
    public async Task Shipping_requires_acceptance_first()
    {
        using var w = new World();
        await w.CheckoutAsync();

        using var s = new Services(w.Db);
        var ex = await Assert.ThrowsAsync<ConflictException>(() => s.Sales.CompleteSaleItemByIdAsync(s.User(w.Seller), w.ItemId));
        Assert.Equal(ErrorCodes.OrderItemInvalidStatus, ex.Code);
    }

    [Fact]
    public async Task Shipping_cancels_everyone_still_waiting_for_the_book()
    {
        using var w = new World();
        var waiter = w.Db.AddUser();
        await w.CheckoutAsync();
        CartTests.SeedWaiter(w.Db, w.Book, waiter);
        using (var s = new Services(w.Db)) await s.Sales.AcceptSaleItemByIdAsync(s.User(w.Seller), w.ItemId);

        using (var s = new Services(w.Db)) await s.Sales.CompleteSaleItemByIdAsync(s.User(w.Seller), w.ItemId);

        using var ctx = w.Db.NewContext();
        Assert.Equal(WaitlistStatus.Canceled, (await ctx.Waitlists.AsNoTracking().SingleAsync()).WaitlistStatus);
        Assert.Single(w.Db.NotificationsFor(waiter, NotificationType.WaitlistCanceled));
    }

    [Fact]
    public async Task Buyer_cannot_confirm_receipt_before_the_seller_has_sent_the_book()
    {
        using var w = new World();
        await w.CheckoutAsync();
        using (var s = new Services(w.Db)) await s.Sales.AcceptSaleItemByIdAsync(s.User(w.Seller), w.ItemId);

        using var buyer = new Services(w.Db);
        var ex = await Assert.ThrowsAsync<ConflictException>(() => buyer.Orders.CompleteOrderItemByIdAsync(buyer.User(w.Buyer), w.ItemId));
        Assert.Equal(ErrorCodes.OrderItemInvalidStatus, ex.Code);
    }

    [Fact]
    public async Task A_canceled_order_cannot_be_acted_on_any_more()
    {
        using var w = new World();
        await w.CheckoutAsync();
        using (var s = new Services(w.Db)) await s.Sales.RejectSaleItemByIdAsync(s.User(w.Seller), w.ItemId);

        using var again = new Services(w.Db);
        var ex = await Assert.ThrowsAsync<ConflictException>(() => again.Sales.AcceptSaleItemByIdAsync(again.User(w.Seller), w.ItemId));
        Assert.Equal(ErrorCodes.OrderInvalidStatus, ex.Code);
    }

    // ===== 授權：不是自己的資料一律當作不存在 =====

    [Fact]
    public async Task Only_the_seller_of_an_item_can_act_on_it()
    {
        using var w = new World();
        var stranger = w.Db.AddUser();
        await w.CheckoutAsync();
        using var s = new Services(w.Db);

        Assert.Null(await s.Sales.AcceptSaleItemByIdAsync(s.User(stranger), w.ItemId));
        Assert.Null(await s.Sales.AcceptSaleItemByIdAsync(s.User(w.Buyer), w.ItemId));   // 買家也不行
        Assert.Null(await s.Sales.RejectSaleItemByIdAsync(s.User(stranger), w.ItemId));
        Assert.Null(await s.Sales.CompleteSaleItemByIdAsync(s.User(stranger), w.ItemId));
        Assert.Null(await s.Sales.GetSaleItemByIdAsync(s.User(stranger), w.ItemId));
        Assert.Equal(OrderItemStatus.Pending, w.ItemStatus());
    }

    [Fact]
    public async Task Only_the_buyer_can_confirm_receipt()
    {
        using var w = new World();
        var stranger = w.Db.AddUser();
        await w.CheckoutAsync();
        using var s = new Services(w.Db);

        Assert.Null(await s.Orders.CompleteOrderItemByIdAsync(s.User(stranger), w.ItemId));
        Assert.Null(await s.Orders.CompleteOrderItemByIdAsync(s.User(w.Seller), w.ItemId));
    }

    [Fact]
    public async Task Orders_are_visible_to_the_buyer_only_and_items_to_buyer_or_seller()
    {
        using var w = new World();
        var stranger = w.Db.AddUser();
        await w.CheckoutAsync();
        using var s = new Services(w.Db);

        Assert.NotNull(await s.Orders.GetOrderByIdAsync(s.User(w.Buyer), w.OrderId));
        Assert.Null(await s.Orders.GetOrderByIdAsync(s.User(w.Seller), w.OrderId));
        Assert.Null(await s.Orders.GetOrderByIdAsync(s.User(stranger), w.OrderId));

        Assert.NotNull(await s.Orders.GetOrderItemByIdAsync(s.User(w.Buyer), w.ItemId));
        Assert.NotNull(await s.Orders.GetOrderItemByIdAsync(s.User(w.Seller), w.ItemId));
        Assert.Null(await s.Orders.GetOrderItemByIdAsync(s.User(stranger), w.ItemId));

        Assert.Empty(await s.Orders.GetAllOrderAsync(s.User(stranger)) ?? []);
        Assert.Single((await s.Orders.GetAllOrderAsync(s.User(w.Buyer)))!);
    }

    [Fact]
    public async Task Sales_list_can_be_filtered_by_item_status()
    {
        using var w = new World();
        var second = w.Db.AddUserBook(w.Seller);
        await w.CheckoutAsync(w.Book, second);
        var items = LoadItems(w);
        using (var s = new Services(w.Db)) await s.Sales.AcceptSaleItemByIdAsync(s.User(w.Seller), items[0]);
        using var q = new Services(w.Db);

        Assert.Equal(2, (await q.Sales.GetSaleItemsByStatusAsync(q.User(w.Seller), null))!.Count);
        Assert.Single((await q.Sales.GetSaleItemsByStatusAsync(q.User(w.Seller), OrderItemStatus.Accepted))!);
        Assert.Single((await q.Sales.GetSaleItemsByStatusAsync(q.User(w.Seller), OrderItemStatus.Pending))!);
        Assert.Empty((await q.Sales.GetSaleItemsByStatusAsync(q.User(w.Seller), OrderItemStatus.Completed))!);
    }

    // ===== helpers =====
    private static List<Guid> LoadItems(World w)
    {
        using var ctx = w.Db.NewContext();
        return ctx.OrderItems.AsNoTracking().Where(i => i.OrderId == w.OrderId).OrderBy(i => i.Id).Select(i => i.Id).ToList();
    }

    private static async Task FinishAsync(World w, Guid itemId)
    {
        using (var s = new Services(w.Db)) await s.Sales.AcceptSaleItemByIdAsync(s.User(w.Seller), itemId);
        using (var s = new Services(w.Db)) await s.Sales.CompleteSaleItemByIdAsync(s.User(w.Seller), itemId);
        using (var s = new Services(w.Db)) await s.Orders.CompleteOrderItemByIdAsync(s.User(w.Buyer), itemId);
    }
}
