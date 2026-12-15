using backend.Enums;
using backend.Exceptions;
using backend.Model;
using backend.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace backend.Tests.Data;

public class WaitlistTests
{
    private static async Task<ConflictException> Conflict(Func<Task> act) => await Assert.ThrowsAsync<ConflictException>(act);

    private static (TestDb Db, AppUser Seller, AppUser Waiter, UserBook Book) Reserved(UserBookStatus status = UserBookStatus.Reserved)
    {
        var db = new TestDb();
        var seller = db.AddUser();
        var waiter = db.AddUser();
        return (db, seller, waiter, db.AddUserBook(seller, status: status));
    }

    [Theory]
    [InlineData(UserBookStatus.Reserved)]
    [InlineData(UserBookStatus.WaitForConfirmation)]
    public async Task Can_queue_for_a_book_someone_else_has_reserved(UserBookStatus status)
    {
        var (db, _, waiter, ub) = Reserved(status);
        using var _ = db; using var s = new Services(db);

        var entry = await s.Waitlist.AddOrRemoveWaitlistAsync(ub.Id, true, s.User(waiter));

        Assert.Equal(WaitlistStatus.Waiting, entry!.WaitlistStatus);
    }

    [Fact]
    public async Task Cannot_queue_for_a_book_that_is_freely_available()
    {
        var (db, _, waiter, ub) = Reserved(UserBookStatus.Listed);
        using var _ = db; using var s = new Services(db);

        var ex = await Conflict(() => s.Waitlist.AddOrRemoveWaitlistAsync(ub.Id, true, s.User(waiter)));
        Assert.Equal(ErrorCodes.WaitlistBookAvailable, ex.Code);   // 應該直接加入購物車
    }

    [Theory]
    [InlineData(UserBookStatus.Drafted)]
    [InlineData(UserBookStatus.Delisted)]
    [InlineData(UserBookStatus.InProgress)]
    [InlineData(UserBookStatus.Completed)]
    public async Task Cannot_queue_for_a_book_that_is_not_for_sale(UserBookStatus status)
    {
        var (db, _, waiter, ub) = Reserved(status);
        using var _ = db; using var s = new Services(db);

        var ex = await Conflict(() => s.Waitlist.AddOrRemoveWaitlistAsync(ub.Id, true, s.User(waiter)));
        Assert.Equal(ErrorCodes.WaitlistBookNotListed, ex.Code);
    }

    [Fact]
    public async Task Cannot_queue_for_your_own_book()
    {
        var (db, seller, _, ub) = Reserved();
        using var _ = db; using var s = new Services(db);

        var ex = await Conflict(() => s.Waitlist.AddOrRemoveWaitlistAsync(ub.Id, true, s.User(seller)));
        Assert.Equal(ErrorCodes.WaitlistOwnBook, ex.Code);
    }

    [Fact]
    public async Task Queueing_for_a_missing_book_is_not_found()
    {
        using var db = new TestDb();
        var waiter = db.AddUser();
        using var s = new Services(db);

        await Assert.ThrowsAsync<NotFoundException>(() => s.Waitlist.AddOrRemoveWaitlistAsync(Guid.NewGuid(), true, s.User(waiter)));
    }

    [Fact]
    public async Task Queueing_twice_is_a_conflict()
    {
        var (db, _, waiter, ub) = Reserved();
        using var _ = db; using var s = new Services(db);
        await s.Waitlist.AddOrRemoveWaitlistAsync(ub.Id, true, s.User(waiter));

        var ex = await Conflict(() => s.Waitlist.AddOrRemoveWaitlistAsync(ub.Id, true, s.User(waiter)));
        Assert.Equal(ErrorCodes.WaitlistAlreadyWaiting, ex.Code);
    }

    [Fact]
    public async Task Leaving_the_queue_cancels_the_entry_and_is_idempotent()
    {
        var (db, _, waiter, ub) = Reserved();
        using var _ = db; using var s = new Services(db);
        await s.Waitlist.AddOrRemoveWaitlistAsync(ub.Id, true, s.User(waiter));

        var first = await s.Waitlist.AddOrRemoveWaitlistAsync(ub.Id, false, s.User(waiter));
        var second = await s.Waitlist.AddOrRemoveWaitlistAsync(ub.Id, false, s.User(waiter));

        Assert.Equal(WaitlistStatus.Canceled, first!.WaitlistStatus);
        Assert.Equal(WaitlistStatus.Canceled, second!.WaitlistStatus);
    }

    [Fact]
    public async Task Leaving_a_queue_you_never_joined_is_not_found()
    {
        var (db, _, waiter, ub) = Reserved();
        using var _ = db; using var s = new Services(db);

        var ex = await Assert.ThrowsAsync<NotFoundException>(() => s.Waitlist.AddOrRemoveWaitlistAsync(ub.Id, false, s.User(waiter)));
        Assert.Equal(ErrorCodes.WaitlistNotFound, ex.Code);
    }

    [Fact]
    public async Task A_promoted_waiter_must_remove_the_book_from_the_cart_instead_of_leaving_the_queue()
    {
        var (db, _, waiter, ub) = Reserved();
        using var _ = db; using var s = new Services(db);
        await s.Waitlist.AddOrRemoveWaitlistAsync(ub.Id, true, s.User(waiter));
        using (var ctx = db.NewContext())
            await ctx.Waitlists.ExecuteUpdateAsync(w => w.SetProperty(x => x.WaitlistStatus, WaitlistStatus.Accepted));
        using var s2 = new Services(db);

        var ex = await Conflict(() => s2.Waitlist.AddOrRemoveWaitlistAsync(ub.Id, false, s2.User(waiter)));
        Assert.Equal(ErrorCodes.WaitlistInvalidStatus, ex.Code);
    }

    [Fact]
    public async Task A_waiter_the_seller_rejected_cannot_queue_again()
    {
        var (db, _, waiter, ub) = Reserved();
        using var _ = db;
        Cart(db, ub, waiter, WaitlistStatus.Rejected);
        using var s = new Services(db);

        var ex = await Conflict(() => s.Waitlist.AddOrRemoveWaitlistAsync(ub.Id, true, s.User(waiter)));
        Assert.Equal(ErrorCodes.WaitlistRejected, ex.Code);
    }

    [Theory]
    [InlineData(WaitlistStatus.Canceled)]
    [InlineData(WaitlistStatus.Accepted)]
    public async Task Requeueing_after_cancel_or_after_a_past_promotion_goes_to_the_back_of_the_line(WaitlistStatus previous)
    {
        var (db, _, waiter, ub) = Reserved();
        using var _ = db;
        var other = db.AddUser();
        var old = Services.Start.UtcDateTime.AddDays(-1);
        Cart(db, ub, waiter, previous, old);
        Cart(db, ub, other, WaitlistStatus.Waiting, old.AddHours(1));
        using var s = new Services(db);

        var entry = await s.Waitlist.AddOrRemoveWaitlistAsync(ub.Id, true, s.User(waiter));

        Assert.Equal(WaitlistStatus.Waiting, entry!.WaitlistStatus);
        using var ctx = db.NewContext();
        var ordered = await ctx.Waitlists.AsNoTracking().OrderBy(w => w.CreatedAt).Select(w => w.WaiterId).ToListAsync();
        Assert.Equal([other.Id, waiter.Id], ordered);
    }

    [Fact]
    public async Task Removing_the_waitlist_cancels_only_those_still_waiting_and_notifies_them_once()
    {
        var (db, _, w1, ub) = Reserved();
        using var _ = db;
        var w2 = db.AddUser(); var w3 = db.AddUser();
        Cart(db, ub, w1, WaitlistStatus.Waiting);
        Cart(db, ub, w2, WaitlistStatus.Canceled);
        Cart(db, ub, w3, WaitlistStatus.Accepted);
        using var s = new Services(db);

        var affected = await s.Waitlist.RemoveWaitlistAsync(ub.Id);
        s.Ctx.SaveChanges();

        Assert.Equal([w1.AccountId], affected!.Select(u => u.AccountId));
        Assert.Single(db.NotificationsFor(w1, NotificationType.WaitlistCanceled));
        Assert.Empty(db.NotificationsFor(w2));
        Assert.Empty(db.NotificationsFor(w3));

        using var s2 = new Services(db);
        Assert.Null(await s2.Waitlist.RemoveWaitlistAsync(ub.Id));   // 再呼叫一次：沒有人還在等
    }

    [Fact]
    public async Task My_waiting_books_lists_only_active_entries_newest_first()
    {
        var (db, _, waiter, ub) = Reserved();
        using var _ = db;
        var ub2 = db.AddUserBook(db.AddUser(), status: UserBookStatus.Reserved);
        var ub3 = db.AddUserBook(db.AddUser(), status: UserBookStatus.Reserved);
        Cart(db, ub, waiter, WaitlistStatus.Waiting, Services.Start.UtcDateTime.AddHours(-2));
        Cart(db, ub2, waiter, WaitlistStatus.Waiting, Services.Start.UtcDateTime.AddHours(-1));
        Cart(db, ub3, waiter, WaitlistStatus.Canceled);
        using var s = new Services(db);

        var mine = await s.Waitlist.GetMyWaitingBooksAsync(s.User(waiter));

        Assert.Equal([ub2.Id, ub.Id], mine.Select(m => m.UserBookId));
    }

    private static void Cart(TestDb db, UserBook ub, AppUser waiter, WaitlistStatus status, DateTime? at = null)
        => CartTests.SeedWaiter(db, ub, waiter, status, at);
}
