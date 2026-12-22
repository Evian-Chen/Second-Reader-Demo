using backend.Data;
using backend.Enums;
using backend.Exceptions;
using backend.Model;
using backend.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace backend.Tests.Data;

public class StateTransitionsTests
{
    [Fact]
    public async Task Transition_succeeds_when_current_status_matches()
    {
        using var db = new TestDb();
        var ub = db.AddUserBook(db.AddUser());
        await using var ctx = db.NewContext();

        await ctx.TransitionUserBookAsync(ub.Id, UserBookStatus.Listed, UserBookStatus.Reserved);

        Assert.Equal(UserBookStatus.Reserved, db.StatusOf(ub.Id));
    }

    [Fact]
    public async Task Transition_fails_with_conflict_when_someone_else_changed_the_status_first()
    {
        using var db = new TestDb();
        var ub = db.AddUserBook(db.AddUser());

        await using var first = db.NewContext();
        await using var second = db.NewContext();
        await first.TransitionUserBookAsync(ub.Id, UserBookStatus.Listed, UserBookStatus.Reserved);

        // 第二個請求仍以為書是 Listed：條件式更新影響 0 列 → 409
        var ex = await Assert.ThrowsAsync<ConflictException>(() =>
            second.TransitionUserBookAsync(ub.Id, UserBookStatus.Listed, UserBookStatus.Reserved));

        Assert.Equal(ErrorCodes.BookStatusChanged, ex.Code);
        Assert.Equal(UserBookStatus.Reserved, db.StatusOf(ub.Id));
    }

    [Fact]
    public async Task Transition_of_a_missing_book_is_not_found()
    {
        using var db = new TestDb();
        await using var ctx = db.NewContext();

        var ex = await Assert.ThrowsAsync<NotFoundException>(() =>
            ctx.TransitionUserBookAsync(Guid.NewGuid(), UserBookStatus.Listed, UserBookStatus.Reserved));
        Assert.Equal(ErrorCodes.BookNotFound, ex.Code);
    }

    [Fact]
    public async Task Illegal_transition_is_rejected_before_touching_the_database()
    {
        using var db = new TestDb();
        var ub = db.AddUserBook(db.AddUser());
        await using var ctx = db.NewContext();

        await Assert.ThrowsAsync<ConflictException>(() =>
            ctx.TransitionUserBookAsync(ub.Id, UserBookStatus.Listed, UserBookStatus.Completed));
        Assert.Equal(UserBookStatus.Listed, db.StatusOf(ub.Id));
    }

    [Fact]
    public async Task Transition_reloads_the_tracked_entity()
    {
        using var db = new TestDb();
        var ub = db.AddUserBook(db.AddUser());
        await using var ctx = db.NewContext();
        var tracked = await ctx.UserBooks.FirstAsync(u => u.Id == ub.Id);

        await ctx.TransitionUserBookAsync(ub.Id, UserBookStatus.Listed, UserBookStatus.Reserved);

        Assert.Equal(UserBookStatus.Reserved, tracked.UserBookStatus);
    }

    [Fact]
    public async Task Order_item_transition_checks_the_current_status()
    {
        using var db = new TestDb();
        var (orderId, itemId) = SeedOrder(db, OrderItemStatus.Pending);
        await using var ctx = db.NewContext();

        await ctx.TransitionOrderItemAsync(itemId, OrderItemStatus.Pending, OrderItemStatus.Accepted);
        var ex = await Assert.ThrowsAsync<ConflictException>(() =>
            ctx.TransitionOrderItemAsync(itemId, OrderItemStatus.Pending, OrderItemStatus.Accepted));
        Assert.Equal(ErrorCodes.OrderItemInvalidStatus, ex.Code);
    }

    [Fact]
    public async Task Order_status_is_derived_from_its_items_and_only_written_on_change()
    {
        using var db = new TestDb();
        var (orderId, itemId) = SeedOrder(db, OrderItemStatus.Rejected);
        await using var ctx = db.NewContext();

        await ctx.RefreshOrderStatusAsync(orderId);   // 唯一的項目被拒絕 → 訂單取消

        await using var check = db.NewContext();
        Assert.Equal(OrderStatus.Canceled, (await check.Orders.AsNoTracking().FirstAsync(o => o.Id == orderId)).OrderStatus);

        await ctx.RefreshOrderStatusAsync(orderId);   // 沒有變化 → 不應丟例外
    }

    [Fact]
    public async Task RunInTransaction_rolls_back_everything_when_the_work_throws()
    {
        using var db = new TestDb();
        await using var ctx = db.NewContext();

        await Assert.ThrowsAsync<InvalidOperationException>(() => ctx.RunInTransactionAsync(async () =>
        {
            ctx.Books.Add(new Book { Title = "x", ISBN = "9780000000001" });
            await ctx.SaveChangesAsync();
            throw new InvalidOperationException("boom");
        }));

        await using var check = db.NewContext();
        Assert.Empty(check.Books);
    }

    [Fact]
    public async Task RunInTransaction_returns_the_value_and_commits()
    {
        using var db = new TestDb();
        await using var ctx = db.NewContext();

        var result = await ctx.RunInTransactionAsync(async () =>
        {
            ctx.Books.Add(new Book { Title = "x", ISBN = "9780000000002" });
            await ctx.SaveChangesAsync();
            return 42;
        });

        Assert.Equal(42, result);
        await using var check = db.NewContext();
        Assert.Single(check.Books);
    }

    [Fact]
    public async Task Nested_RunInTransaction_joins_the_outer_transaction()
    {
        using var db = new TestDb();
        await using var ctx = db.NewContext();

        await Assert.ThrowsAsync<InvalidOperationException>(() => ctx.RunInTransactionAsync(async () =>
        {
            await ctx.RunInTransactionAsync(async () =>
            {
                ctx.Books.Add(new Book { Title = "inner", ISBN = "9780000000003" });
                await ctx.SaveChangesAsync();
            });
            throw new InvalidOperationException("outer fails after inner succeeded");
        }));

        await using var check = db.NewContext();
        Assert.Empty(check.Books);  // 內層沒有自己 commit，外層失敗一起回滾
    }

    private static (Guid OrderId, Guid ItemId) SeedOrder(TestDb db, OrderItemStatus status)
    {
        var seller = db.AddUser();
        var buyer = db.AddUser();
        var ub = db.AddUserBook(seller, status: UserBookStatus.WaitForConfirmation);
        using var ctx = db.NewContext();
        var order = new Order { BuyerId = buyer.Id };
        var item = new OrderItem
        {
            Order = order,
            UserBookId = ub.Id,
            OrderItemStatus = status,
            SellerAccountIdSnapshot = seller.AccountId,
            SellerId = seller.Id,
            Price = 100,
        };
        ctx.Orders.Add(order);
        ctx.OrderItems.Add(item);
        ctx.SaveChanges();
        return (order.Id, item.Id);
    }
}
