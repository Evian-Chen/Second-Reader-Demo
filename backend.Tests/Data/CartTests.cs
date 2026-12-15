using backend.Dto.Order;
using backend.Enums;
using backend.Exceptions;
using backend.Model;
using backend.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace backend.Tests.Data;

public class CartTests
{
    private static async Task<T> Throws<T>(Func<Task> act) where T : AppException => await Assert.ThrowsAsync<T>(act);

    // ===== 加入購物車 =====

    [Fact]
    public async Task Adding_a_listed_book_reserves_it_and_sets_a_24_hour_expiry()
    {
        using var db = new TestDb();
        var seller = db.AddUser(); var buyer = db.AddUser();
        var ub = db.AddUserBook(seller);
        using var s = new Services(db);

        var item = await s.Cart.AddItemToCartByIdAsync(s.User(buyer), ub.Id);

        Assert.NotNull(item);
        Assert.Equal(ub.Id, item!.UserBookId);
        Assert.Equal(UserBookStatus.Reserved, db.StatusOf(ub.Id));
        using var ctx = db.NewContext();
        var row = await ctx.CartItems.AsNoTracking().SingleAsync();
        Assert.Equal(Services.Start.UtcDateTime, row.LockedAt);
        Assert.Equal(Services.Start.UtcDateTime.AddHours(24), row.ExpiredAt);
    }

    [Fact]
    public async Task Reservation_duration_comes_from_the_options()
    {
        using var db = new TestDb();
        var ub = db.AddUserBook(db.AddUser());
        var buyer = db.AddUser();
        using var s = new Services(db, options: new() { ReservationDuration = TimeSpan.FromMinutes(30) });

        await s.Cart.AddItemToCartByIdAsync(s.User(buyer), ub.Id);

        using var ctx = db.NewContext();
        Assert.Equal(Services.Start.UtcDateTime.AddMinutes(30), (await ctx.CartItems.SingleAsync()).ExpiredAt);
    }

    [Fact]
    public async Task Adding_the_same_book_twice_is_idempotent()
    {
        using var db = new TestDb();
        var ub = db.AddUserBook(db.AddUser());
        var buyer = db.AddUser();
        using var s = new Services(db);

        await s.Cart.AddItemToCartByIdAsync(s.User(buyer), ub.Id);
        var again = await s.Cart.AddItemToCartByIdAsync(s.User(buyer), ub.Id);

        Assert.NotNull(again);
        using var ctx = db.NewContext();
        Assert.Equal(1, await ctx.CartItems.CountAsync());
        Assert.Equal(1, await ctx.Carts.CountAsync());
    }

    [Fact]
    public async Task A_seller_cannot_add_their_own_book()
    {
        using var db = new TestDb();
        var seller = db.AddUser();
        var ub = db.AddUserBook(seller);
        using var s = new Services(db);

        var ex = await Throws<ConflictException>(() => s.Cart.AddItemToCartByIdAsync(s.User(seller), ub.Id));
        Assert.Equal(ErrorCodes.CartCannotAddOwnBook, ex.Code);
    }

    [Fact]
    public async Task Adding_a_missing_book_is_not_found()
    {
        using var db = new TestDb();
        var buyer = db.AddUser();
        using var s = new Services(db);

        var ex = await Throws<NotFoundException>(() => s.Cart.AddItemToCartByIdAsync(s.User(buyer), Guid.NewGuid()));
        Assert.Equal(ErrorCodes.BookNotFound, ex.Code);
    }

    [Theory]
    [InlineData(UserBookStatus.Drafted)]
    [InlineData(UserBookStatus.Delisted)]
    [InlineData(UserBookStatus.InProgress)]
    [InlineData(UserBookStatus.Completed)]
    public async Task A_book_that_is_not_on_the_shelf_cannot_be_added(UserBookStatus status)
    {
        using var db = new TestDb();
        var ub = db.AddUserBook(db.AddUser(), status: status);
        var buyer = db.AddUser();
        using var s = new Services(db);

        var ex = await Throws<ConflictException>(() => s.Cart.AddItemToCartByIdAsync(s.User(buyer), ub.Id));
        Assert.Equal(ErrorCodes.CartBookNotListed, ex.Code);
    }

    [Theory]
    [InlineData(UserBookStatus.Reserved)]
    [InlineData(UserBookStatus.WaitForConfirmation)]
    public async Task A_book_reserved_by_someone_else_cannot_be_added(UserBookStatus status)
    {
        using var db = new TestDb();
        var ub = db.AddUserBook(db.AddUser(), status: status);
        var buyer = db.AddUser();
        using var s = new Services(db);

        var ex = await Throws<ConflictException>(() => s.Cart.AddItemToCartByIdAsync(s.User(buyer), ub.Id));
        Assert.Equal(ErrorCodes.CartBookReservedByOthers, ex.Code);
    }

    [Fact]
    public async Task Second_buyer_loses_the_race_and_gets_a_conflict()
    {
        using var db = new TestDb();
        var ub = db.AddUserBook(db.AddUser());
        var b1 = db.AddUser(); var b2 = db.AddUser();
        using var first = new Services(db);
        using var second = new Services(db);

        await first.Cart.AddItemToCartByIdAsync(first.User(b1), ub.Id);
        var ex = await Throws<ConflictException>(() => second.Cart.AddItemToCartByIdAsync(second.User(b2), ub.Id));

        Assert.Equal(ErrorCodes.CartBookReservedByOthers, ex.Code);
        using var ctx = db.NewContext();
        Assert.Equal(1, await ctx.CartItems.CountAsync());
    }

    [Fact]
    public async Task Others_cannot_jump_the_queue_while_somebody_is_waiting()
    {
        using var db = new TestDb();
        var ub = db.AddUserBook(db.AddUser());
        var waiter = db.AddUser(); var other = db.AddUser();
        SeedWaiter(db, ub, waiter);
        using var s = new Services(db);

        var ex = await Throws<ConflictException>(() => s.Cart.AddItemToCartByIdAsync(s.User(other), ub.Id));
        Assert.Equal(ErrorCodes.CartWaitlistInProgress, ex.Code);
        Assert.Equal(UserBookStatus.Listed, db.StatusOf(ub.Id));
    }

    // ===== 移除 / 清空 =====

    [Fact]
    public async Task Removing_an_item_puts_the_book_back_on_the_shelf()
    {
        using var db = new TestDb();
        var ub = db.AddUserBook(db.AddUser());
        var buyer = db.AddUser();
        using var s = new Services(db);
        await s.Cart.AddItemToCartByIdAsync(s.User(buyer), ub.Id);

        var removed = await s.Cart.DeleteItemFromCartByIdAsync(s.User(buyer), ub.Id);

        Assert.NotNull(removed);
        Assert.Equal(UserBookStatus.Listed, db.StatusOf(ub.Id));
        using var ctx = db.NewContext();
        Assert.Empty(ctx.CartItems);
    }

    [Fact]
    public async Task Removing_something_that_is_not_in_the_cart_returns_null()
    {
        using var db = new TestDb();
        var ub = db.AddUserBook(db.AddUser());
        var buyer = db.AddUser();
        using var s = new Services(db);

        Assert.Null(await s.Cart.DeleteItemFromCartByIdAsync(s.User(buyer), ub.Id));  // 還沒有購物車
        await s.Cart.GetCartAsync(s.User(buyer));
        Assert.Null(await s.Cart.DeleteItemFromCartByIdAsync(s.User(buyer), ub.Id));  // 有購物車但沒這本書
    }

    [Fact]
    public async Task Removing_an_item_promotes_the_first_waiter_with_a_fresh_expiry_and_a_notification()
    {
        using var db = new TestDb();
        var ub = db.AddUserBook(db.AddUser());
        var holder = db.AddUser(); var w1 = db.AddUser(); var w2 = db.AddUser();
        using var s = new Services(db);
        await s.Cart.AddItemToCartByIdAsync(s.User(holder), ub.Id);
        SeedWaiter(db, ub, w2, queuedAt: Services.Start.UtcDateTime.AddMinutes(5));
        SeedWaiter(db, ub, w1, queuedAt: Services.Start.UtcDateTime.AddMinutes(1));  // 比較早排隊
        s.Time.Advance(TimeSpan.FromHours(2));

        await s.Cart.DeleteItemFromCartByIdAsync(s.User(holder), ub.Id);

        using var ctx = db.NewContext();
        var item = await ctx.CartItems.Include(i => i.Cart).SingleAsync();
        Assert.Equal(w1.Id, item.Cart!.UserId);                                            // 排最前面的人拿到
        Assert.Equal(UserBookStatus.Reserved, db.StatusOf(ub.Id));
        Assert.Equal(Services.Start.UtcDateTime.AddHours(2 + 24), item.ExpiredAt);         // 新的 24 小時
        var waits = await ctx.Waitlists.AsNoTracking().ToDictionaryAsync(w => w.WaiterId, w => w.WaitlistStatus);
        Assert.Equal(WaitlistStatus.Accepted, waits[w1.Id]);
        Assert.Equal(WaitlistStatus.Waiting, waits[w2.Id]);
        Assert.Single(db.NotificationsFor(w1, NotificationType.WaitlistAccepted));
        Assert.Empty(db.NotificationsFor(w2, NotificationType.WaitlistAccepted));
    }

    [Fact]
    public async Task Waitlist_entries_that_are_not_waiting_are_skipped_during_promotion()
    {
        using var db = new TestDb();
        var ub = db.AddUserBook(db.AddUser());
        var holder = db.AddUser(); var canceled = db.AddUser(); var waiting = db.AddUser();
        using var s = new Services(db);
        await s.Cart.AddItemToCartByIdAsync(s.User(holder), ub.Id);
        SeedWaiter(db, ub, canceled, WaitlistStatus.Canceled, Services.Start.UtcDateTime.AddMinutes(1));
        SeedWaiter(db, ub, waiting, WaitlistStatus.Waiting, Services.Start.UtcDateTime.AddMinutes(2));

        await s.Cart.DeleteItemFromCartByIdAsync(s.User(holder), ub.Id);

        using var ctx = db.NewContext();
        Assert.Equal(waiting.Id, (await ctx.CartItems.Include(i => i.Cart).SingleAsync()).Cart!.UserId);
    }

    [Fact]
    public async Task A_holder_who_came_from_the_waitlist_can_requeue_immediately_after_leaving()
    {
        using var db = new TestDb();
        var ub = db.AddUserBook(db.AddUser());
        var holder = db.AddUser(); var promoted = db.AddUser();
        using var s = new Services(db);
        await s.Cart.AddItemToCartByIdAsync(s.User(holder), ub.Id);
        SeedWaiter(db, ub, promoted);
        await s.Cart.DeleteItemFromCartByIdAsync(s.User(holder), ub.Id);  // promoted 取得

        using var s2 = new Services(db);
        await s2.Cart.DeleteItemFromCartByIdAsync(s2.User(promoted), ub.Id);  // promoted 自己放棄

        using var ctx = db.NewContext();
        var entry = await ctx.Waitlists.AsNoTracking().SingleAsync(w => w.WaiterId == promoted.Id);
        Assert.Equal(WaitlistStatus.Canceled, entry.WaitlistStatus);   // 之後可以重新排隊
        Assert.Equal(UserBookStatus.Listed, db.StatusOf(ub.Id));
    }

    [Fact]
    public async Task Clearing_the_cart_releases_every_book()
    {
        using var db = new TestDb();
        var seller = db.AddUser(); var buyer = db.AddUser();
        var a = db.AddUserBook(seller); var b = db.AddUserBook(seller);
        using var s = new Services(db);
        await s.Cart.AddItemToCartByIdAsync(s.User(buyer), a.Id);
        await s.Cart.AddItemToCartByIdAsync(s.User(buyer), b.Id);

        var dto = await s.Cart.DeleteAllCartAsync(s.User(buyer));

        Assert.Equal(2, dto!.CartItems.Count);  // 回傳清空前的內容
        Assert.Equal(UserBookStatus.Listed, db.StatusOf(a.Id));
        Assert.Equal(UserBookStatus.Listed, db.StatusOf(b.Id));
        using var ctx = db.NewContext();
        Assert.Empty(ctx.CartItems);
    }

    [Fact]
    public async Task Clearing_a_missing_cart_returns_null()
    {
        using var db = new TestDb();
        var buyer = db.AddUser();
        using var s = new Services(db);
        Assert.Null(await s.Cart.DeleteAllCartAsync(s.User(buyer)));
    }

    // ===== 結帳 =====

    private static CheckoutCartDto Checkout(params UserBook[] books) => new()
    {
        BookMethodsPair = books.ToDictionary(b => b.Id,
            _ => new Methods { PaymentMethod = PayMethod.Cash, DeliveryMethod = DeliveryMethod.FaceToFace }),
    };

    [Fact]
    public async Task Checkout_creates_the_order_moves_books_on_and_notifies_both_sides()
    {
        using var db = new TestDb();
        var seller = db.AddUser(); var buyer = db.AddUser();
        var a = db.AddUserBook(seller, price: 120); var b = db.AddUserBook(seller, price: 80);
        using var s = new Services(db);
        await s.Cart.AddItemToCartByIdAsync(s.User(buyer), a.Id);
        await s.Cart.AddItemToCartByIdAsync(s.User(buyer), b.Id);

        var order = await s.Cart.CreateOrderAsync(s.User(buyer), Checkout(a, b));

        Assert.Equal(2, order.OrderItems.Count);
        Assert.All(order.OrderItems, i => Assert.Equal(OrderItemStatus.Pending, i.OrderItemStatus));
        Assert.All(order.OrderItems, i => Assert.Equal(PayMethod.Cash, i.BuyerPayMethod));
        Assert.All(order.OrderItems, i => Assert.Equal(seller.AccountId, i.SellerAccountId));
        Assert.Equal(UserBookStatus.WaitForConfirmation, db.StatusOf(a.Id));
        Assert.Equal(UserBookStatus.WaitForConfirmation, db.StatusOf(b.Id));

        using var ctx = db.NewContext();
        var saved = await ctx.Orders.AsNoTracking().SingleAsync();
        Assert.Equal(200, saved.TotalAmount);
        Assert.Equal(OrderStatus.PendingSellerConfirm, saved.OrderStatus);
        Assert.Empty(ctx.CartItems);      // 購物車已清掉
        Assert.Empty(ctx.Carts);

        Assert.Single(db.NotificationsFor(buyer, NotificationType.OrderCreated));
        Assert.Equal(2, db.NotificationsFor(seller, NotificationType.OrderRequest).Count);  // 每本書一則
    }

    [Fact]
    public async Task Checkout_takes_a_price_snapshot_at_checkout_time()
    {
        using var db = new TestDb();
        var seller = db.AddUser(); var buyer = db.AddUser();
        var book = db.AddBook(title: "Dune", isbn: "9780441013593");
        var ub = db.AddUserBook(seller, book, price: 250);
        using var s = new Services(db);
        await s.Cart.AddItemToCartByIdAsync(s.User(buyer), ub.Id);

        var order = await s.Cart.CreateOrderAsync(s.User(buyer), Checkout(ub));

        var item = order.OrderItems.Single();
        Assert.Equal(250, item.Price);
        Assert.Equal("Dune", item.BookTitle);
        Assert.Equal("9780441013593", item.BookISBN);
        Assert.Equal(BookCondition.Good, item.BookCondition);
    }

    [Fact]
    public async Task Checkout_of_an_empty_or_missing_cart_is_a_conflict()
    {
        using var db = new TestDb();
        var buyer = db.AddUser();
        using var s = new Services(db);

        var none = await Throws<ConflictException>(() => s.Cart.CreateOrderAsync(s.User(buyer), new()));
        Assert.Equal(ErrorCodes.CartEmpty, none.Code);

        await s.Cart.GetCartAsync(s.User(buyer));  // 建立空購物車
        var empty = await Throws<ConflictException>(() => s.Cart.CreateOrderAsync(s.User(buyer), new()));
        Assert.Equal(ErrorCodes.CartEmpty, empty.Code);
    }

    [Fact]
    public async Task Checkout_of_an_expired_reservation_is_rejected()
    {
        using var db = new TestDb();
        var ub = db.AddUserBook(db.AddUser());
        var buyer = db.AddUser();
        using var s = new Services(db);
        await s.Cart.AddItemToCartByIdAsync(s.User(buyer), ub.Id);
        s.Time.Advance(TimeSpan.FromHours(24) + TimeSpan.FromSeconds(1));

        var ex = await Throws<ConflictException>(() => s.Cart.CreateOrderAsync(s.User(buyer), Checkout(ub)));

        Assert.Equal(ErrorCodes.CartItemExpired, ex.Code);
        Assert.Equal(UserBookStatus.Reserved, db.StatusOf(ub.Id));
    }

    [Fact]
    public async Task Checkout_exactly_at_the_expiry_instant_still_works()
    {
        using var db = new TestDb();
        var ub = db.AddUserBook(db.AddUser());
        var buyer = db.AddUser();
        using var s = new Services(db);
        await s.Cart.AddItemToCartByIdAsync(s.User(buyer), ub.Id);
        s.Time.Advance(TimeSpan.FromHours(24));

        var order = await s.Cart.CreateOrderAsync(s.User(buyer), Checkout(ub));
        Assert.Single(order.OrderItems);
    }

    [Fact]
    public async Task Checkout_requires_a_method_pair_for_every_book()
    {
        using var db = new TestDb();
        var seller = db.AddUser(); var buyer = db.AddUser();
        var a = db.AddUserBook(seller); var b = db.AddUserBook(seller);
        using var s = new Services(db);
        await s.Cart.AddItemToCartByIdAsync(s.User(buyer), a.Id);
        await s.Cart.AddItemToCartByIdAsync(s.User(buyer), b.Id);

        var ex = await Throws<BadRequestException>(() => s.Cart.CreateOrderAsync(s.User(buyer), Checkout(a)));  // 少了 b

        Assert.Equal(ErrorCodes.CheckoutMethodMissing, ex.Code);
        using var ctx = db.NewContext();
        Assert.Empty(ctx.Orders);                                          // 沒有半筆訂單
        Assert.Equal(UserBookStatus.Reserved, db.StatusOf(a.Id));          // 兩本書都還保留著
        Assert.Equal(UserBookStatus.Reserved, db.StatusOf(b.Id));
        Assert.Equal(2, await ctx.CartItems.CountAsync());
    }

    [Fact]
    public async Task Checkout_rejects_methods_the_seller_does_not_offer()
    {
        using var db = new TestDb();
        var ub = db.AddUserBook(db.AddUser());  // 只接受 Cash + FaceToFace
        var buyer = db.AddUser();
        using var s = new Services(db);
        await s.Cart.AddItemToCartByIdAsync(s.User(buyer), ub.Id);

        var pay = await Throws<BadRequestException>(() => s.Cart.CreateOrderAsync(s.User(buyer), new()
        {
            BookMethodsPair = { [ub.Id] = new Methods { PaymentMethod = PayMethod.BankTransfer, DeliveryMethod = DeliveryMethod.FaceToFace } },
        }));
        Assert.Equal(ErrorCodes.CheckoutPayMethodNotAllowed, pay.Code);

        var delivery = await Throws<BadRequestException>(() => s.Cart.CreateOrderAsync(s.User(buyer), new()
        {
            BookMethodsPair = { [ub.Id] = new Methods { PaymentMethod = PayMethod.Cash, DeliveryMethod = DeliveryMethod.Mail } },
        }));
        Assert.Equal(ErrorCodes.CheckoutDeliveryMethodNotAllowed, delivery.Code);
    }

    [Fact]
    public async Task Checkout_fails_when_a_book_is_no_longer_reserved_for_the_cart()
    {
        using var db = new TestDb();
        var ub = db.AddUserBook(db.AddUser());
        var buyer = db.AddUser();
        using var s = new Services(db);
        await s.Cart.AddItemToCartByIdAsync(s.User(buyer), ub.Id);
        using (var ctx = db.NewContext())   // 模擬賣家 / worker 在這段時間改了狀態
            await ctx.UserBooks.Where(u => u.Id == ub.Id).ExecuteUpdateAsync(x => x.SetProperty(u => u.UserBookStatus, UserBookStatus.Delisted));
        using var s2 = new Services(db);

        var ex = await Throws<ConflictException>(() => s2.Cart.CreateOrderAsync(s2.User(buyer), Checkout(ub)));

        Assert.Equal(ErrorCodes.BookStatusChanged, ex.Code);
        using var check = db.NewContext();
        Assert.Empty(check.Orders);
    }

    // ===== helpers =====
    public static void SeedWaiter(TestDb db, UserBook ub, AppUser waiter, WaitlistStatus status = WaitlistStatus.Waiting, DateTime? queuedAt = null)
    {
        using var ctx = db.NewContext();
        ctx.Waitlists.Add(new Waitlist
        {
            UserBookId = ub.Id,
            WaiterId = waiter.Id,
            WaitlistStatus = status,
            CreatedAt = queuedAt ?? DateTime.UtcNow,
        });
        ctx.SaveChanges();
    }
}
