using backend.Enums;
using backend.Model;
using backend.Service;
using backend.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace backend.Tests.Data;

public class CartExpiryServiceTests
{
    private static readonly TimeSpan Day = TimeSpan.FromHours(24);

    private static async Task<(TestDb Db, AppUser Seller, AppUser Holder, UserBook Book, Services Svc)> InCartAsync(CartOptions? options = null)
    {
        var db = new TestDb();
        var seller = db.AddUser(); var holder = db.AddUser();
        var ub = db.AddUserBook(seller);
        var s = new Services(db, options: options);
        await s.Cart.AddItemToCartByIdAsync(s.User(holder), ub.Id);
        return (db, seller, holder, ub, s);
    }

    [Fact]
    public async Task Nothing_happens_before_the_deadline()
    {
        var (db, _, _, ub, s) = await InCartAsync();
        using var _ = db; using var __ = s;
        s.Time.Advance(Day);   // 剛好到期那一刻還不算逾期

        Assert.Equal(0, await s.Expiry.ProcessExpiredAsync());
        Assert.Equal(UserBookStatus.Reserved, db.StatusOf(ub.Id));
    }

    [Fact]
    public async Task Expired_item_without_a_queue_goes_back_on_the_shelf_and_the_holder_is_told()
    {
        var (db, _, holder, ub, s) = await InCartAsync();
        using var _ = db; using var __ = s;
        s.Time.Advance(Day + TimeSpan.FromMinutes(1));

        var processed = await s.Expiry.ProcessExpiredAsync();

        Assert.Equal(1, processed);
        Assert.Equal(UserBookStatus.Listed, db.StatusOf(ub.Id));    // 修掉「永遠不釋放」的舊 bug
        using var ctx = db.NewContext();
        Assert.Empty(ctx.CartItems);
        Assert.Single(db.NotificationsFor(holder, NotificationType.CartItemExpired));
    }

    [Fact]
    public async Task Expired_item_is_handed_to_the_next_waiter_with_a_fresh_deadline()
    {
        var (db, _, holder, ub, s) = await InCartAsync();
        using var _ = db; using var __ = s;
        var waiter = db.AddUser();
        CartTests.SeedWaiter(db, ub, waiter);
        s.Time.Advance(Day + TimeSpan.FromMinutes(1));

        await s.Expiry.ProcessExpiredAsync();

        using var ctx = db.NewContext();
        var item = await ctx.CartItems.Include(c => c.Cart).SingleAsync();
        Assert.Equal(waiter.Id, item.Cart!.UserId);
        Assert.Equal(s.Time.GetUtcNow().UtcDateTime + Day, item.ExpiredAt);
        Assert.Equal(UserBookStatus.Reserved, db.StatusOf(ub.Id));
        Assert.Single(db.NotificationsFor(waiter, NotificationType.WaitlistAccepted));
        Assert.Single(db.NotificationsFor(holder, NotificationType.CartItemExpired));
    }

    [Fact]
    public async Task A_holder_who_was_promoted_from_the_queue_can_requeue_after_expiring()
    {
        var (db, _, holder, ub, s) = await InCartAsync();
        using var _ = db; using var __ = s;
        var promoted = db.AddUser(); var next = db.AddUser();
        CartTests.SeedWaiter(db, ub, promoted, queuedAt: Services.Start.UtcDateTime.AddMinutes(1));
        CartTests.SeedWaiter(db, ub, next, queuedAt: Services.Start.UtcDateTime.AddMinutes(2));

        s.Time.Advance(Day + TimeSpan.FromMinutes(1));
        await s.Expiry.ProcessExpiredAsync();     // holder 逾期 → promoted 取得
        s.Time.Advance(Day + TimeSpan.FromMinutes(1));
        await s.Expiry.ProcessExpiredAsync();     // promoted 也逾期 → next 取得

        using var ctx = db.NewContext();
        Assert.Equal(next.Id, (await ctx.CartItems.Include(c => c.Cart).SingleAsync()).Cart!.UserId);
        var status = await ctx.Waitlists.AsNoTracking().ToDictionaryAsync(w => w.WaiterId, w => w.WaitlistStatus);
        Assert.Equal(WaitlistStatus.Canceled, status[promoted.Id]);   // 逾期者的排隊紀錄結束，可立即重新排隊
        Assert.Equal(WaitlistStatus.Accepted, status[next.Id]);
    }

    [Fact]
    public async Task Books_already_checked_out_are_not_touched()
    {
        var (db, _, _, ub, s) = await InCartAsync();
        using var _ = db; using var __ = s;
        using (var ctx = db.NewContext())
            await ctx.UserBooks.ExecuteUpdateAsync(u => u.SetProperty(x => x.UserBookStatus, UserBookStatus.WaitForConfirmation));
        s.Time.Advance(Day * 3);

        Assert.Equal(0, await s.Expiry.ProcessExpiredAsync());
        Assert.Equal(UserBookStatus.WaitForConfirmation, db.StatusOf(ub.Id));
    }

    [Fact]
    public async Task Each_run_processes_at_most_the_configured_batch_size_oldest_first()
    {
        var db = new TestDb();
        using var _ = db;
        var seller = db.AddUser();
        var books = Enumerable.Range(0, 3).Select(_ => db.AddUserBook(seller)).ToList();
        using var s = new Services(db, options: new() { ExpiryBatchSize = 2 });
        foreach (var b in books)
        {
            var buyer = db.AddUser();
            await s.Cart.AddItemToCartByIdAsync(s.User(buyer), b.Id);
            s.Time.Advance(TimeSpan.FromMinutes(1));      // 讓每一本的到期時間依序不同
        }
        s.Time.Advance(Day);

        Assert.Equal(2, await s.Expiry.ProcessExpiredAsync());
        Assert.Equal(UserBookStatus.Listed, db.StatusOf(books[0].Id));
        Assert.Equal(UserBookStatus.Listed, db.StatusOf(books[1].Id));
        Assert.Equal(UserBookStatus.Reserved, db.StatusOf(books[2].Id));   // 留給下一輪

        Assert.Equal(1, await s.Expiry.ProcessExpiredAsync());
        Assert.Equal(UserBookStatus.Listed, db.StatusOf(books[2].Id));
    }

    [Fact]
    public async Task Running_again_after_everything_is_released_is_a_no_op()
    {
        var (db, _, _, _, s) = await InCartAsync();
        using var _ = db; using var __ = s;
        s.Time.Advance(Day + TimeSpan.FromMinutes(1));
        await s.Expiry.ProcessExpiredAsync();

        Assert.Equal(0, await s.Expiry.ProcessExpiredAsync());
    }
}
