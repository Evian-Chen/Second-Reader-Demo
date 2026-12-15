using backend.Dto.Me;
using backend.Enums;
using backend.Exceptions;
using backend.Model;
using backend.Repository;
using backend.Service;
using backend.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace backend.Tests.Data;

public class UserTests
{
    private static UpdateUserDto Update(string accountId, string name = "Name", string ig = "", string threads = "") => new()
    {
        AccountId = accountId,
        InstagramAccount = ig,
        ThreadsAccount = threads,
        UserProfile = new UserProfileDto { DisplayName = name, Bio = "bio" },
    };

    private static AppUserService UserService(Services s) =>
        new(s.Ctx, null!, s.Notifications, NullLogger<AppUserService>.Instance);

    // ===== 第一次登入：建立本地使用者 =====

    [Fact]
    public async Task First_login_creates_a_user_with_a_random_account_id_and_a_welcome_notification()
    {
        using var db = new TestDb();
        using var s = new Services(db);

        var user = await UserService(s).EnsureLocalUserAsync("clerk_1", "me@example.com");

        Assert.Equal("clerk_1", user.ClerkUserId);
        Assert.Equal("me@example.com", user.Email);
        Assert.Matches(backend.Util.Accounts.AccountIdPattern, user.AccountId);
        Assert.Single(db.NotificationsFor(user, NotificationType.WelcomeMsg));
        Assert.Equal(backend.Util.Accounts.System, db.NotificationsFor(user).Single().ActorAccountId);
    }

    [Fact]
    public async Task Second_login_returns_the_same_user_without_another_welcome_message()
    {
        using var db = new TestDb();
        AppUser first, again;
        using (var s = new Services(db)) first = await UserService(s).EnsureLocalUserAsync("clerk_1", "me@example.com");
        using (var s = new Services(db)) again = await UserService(s).EnsureLocalUserAsync("clerk_1", "me@example.com");

        Assert.Equal(first.Id, again.Id);
        Assert.Equal(first.AccountId, again.AccountId);
        Assert.Single(db.NotificationsFor(first, NotificationType.WelcomeMsg));
        using var ctx = db.NewContext();
        Assert.Equal(1, await ctx.AppUsers.CountAsync());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Missing_email_claim_falls_back_to_a_placeholder(string? email)
    {
        using var db = new TestDb();
        using var s = new Services(db);

        var user = await UserService(s).EnsureLocalUserAsync("clerk_9", email);

        Assert.Equal("clerk_9@no-email.invalid", user.Email);
    }

    [Fact]
    public async Task A_changed_email_claim_is_synced_on_the_next_login()
    {
        using var db = new TestDb();
        using (var s = new Services(db)) await UserService(s).EnsureLocalUserAsync("clerk_1", "old@example.com");

        using var s2 = new Services(db);
        var user = await UserService(s2).EnsureLocalUserAsync("clerk_1", "  new@example.com ");

        Assert.Equal("new@example.com", user.Email);
        using var ctx = db.NewContext();
        Assert.Equal("new@example.com", (await ctx.AppUsers.AsNoTracking().SingleAsync()).Email);
    }

    [Fact]
    public async Task An_email_already_used_by_another_user_is_not_synced()
    {
        using var db = new TestDb();
        using (var s = new Services(db)) await UserService(s).EnsureLocalUserAsync("clerk_a", "a@example.com");
        using (var s = new Services(db)) await UserService(s).EnsureLocalUserAsync("clerk_b", "b@example.com");

        using var s3 = new Services(db);
        var b = await UserService(s3).EnsureLocalUserAsync("clerk_b", "a@example.com");   // 想改成別人的 email

        Assert.Equal("b@example.com", b.Email);
    }

    [Fact]
    public async Task An_absent_email_claim_never_overwrites_the_stored_email()
    {
        using var db = new TestDb();
        using (var s = new Services(db)) await UserService(s).EnsureLocalUserAsync("clerk_1", "keep@example.com");

        using var s2 = new Services(db);
        var user = await UserService(s2).EnsureLocalUserAsync("clerk_1", null);

        Assert.Equal("keep@example.com", user.Email);
    }

    // ===== 首次設定個人資料 =====

    [Fact]
    public async Task First_time_setup_may_keep_the_generated_account_id()
    {
        using var db = new TestDb();
        var user = db.AddUser("random123abc");
        using var s = new Services(db);
        var repo = new MeRepository(s.Ctx, s.Notifications);

        var updated = await repo.FirstTimeUpdateUserInfoAsync(s.User(user), Update("random123abc", "Alice", "ig", "th"));

        Assert.NotNull(updated);
        Assert.Equal("random123abc", updated!.AccountId);
        Assert.Equal("Alice", updated.UserProfile!.DisplayName);
        Assert.Equal("ig", updated.InstagramAccount);
        using var ctx = db.NewContext();
        Assert.Equal(1, await ctx.UserProfiles.CountAsync());
    }

    [Fact]
    public async Task First_time_setup_may_pick_a_new_account_id_and_carries_related_rows_over()
    {
        using var db = new TestDb();
        var user = db.AddUser("random123abc");
        var other = db.AddUser("someone", withProfile: true);
        var post = Guid.NewGuid();
        using (var ctx = db.NewContext())
        {
            ctx.Notifications.Add(new Notification { ReceiverAccountId = "random123abc", ActorAccountId = backend.Util.Accounts.System, NotificationType = NotificationType.WelcomeMsg });
            ctx.Notifications.Add(new Notification { ReceiverAccountId = "someone", ActorAccountId = "random123abc", NotificationType = NotificationType.PostLiked });
            ctx.UserFollows.Add(new UserFollow { FollowerId = user.Id, FollowedId = other.Id, FollowerAccountId = "random123abc", FollowedAccountId = "someone" });
            ctx.UserFollows.Add(new UserFollow { FollowerId = other.Id, FollowedId = user.Id, FollowerAccountId = "someone", FollowedAccountId = "random123abc" });
            ctx.ReadingPosts.Add(new ReadingPost { Id = post, Title = "t", Content = "c", Rating = 3, AuthorId = user.Id });
            ctx.SaveChanges();
            ctx.Comments.Add(new Comment { Id = Guid.NewGuid(), PostId = post, RootId = Guid.NewGuid(), AuthorId = user.Id, AuthorAccountId = "random123abc", Content = "c" });
            ctx.SaveChanges();
        }
        using var s = new Services(db);

        var updated = await new MeRepository(s.Ctx, s.Notifications).FirstTimeUpdateUserInfoAsync(s.User(user), Update("alice_01"));

        Assert.Equal("alice_01", updated!.AccountId);
        using var check = db.NewContext();
        var notes = await check.Notifications.AsNoTracking().ToListAsync();
        Assert.Contains(notes, n => n.ReceiverAccountId == "alice_01");                 // 收到的通知跟著改名
        Assert.Contains(notes, n => n.ActorAccountId == "alice_01");                    // 觸發的通知也是
        Assert.DoesNotContain(notes, n => n.ReceiverAccountId == "random123abc" || n.ActorAccountId == "random123abc");
        var follows = await check.UserFollows.AsNoTracking().ToListAsync();
        Assert.Contains(follows, f => f.FollowerAccountId == "alice_01");
        Assert.Contains(follows, f => f.FollowedAccountId == "alice_01");
        Assert.Equal("alice_01", (await check.Comments.AsNoTracking().SingleAsync()).AuthorAccountId);
    }

    [Fact]
    public async Task First_time_setup_with_a_taken_account_id_returns_null_and_changes_nothing()
    {
        using var db = new TestDb();
        var user = db.AddUser("random123abc");
        db.AddUser("taken_name");
        using var s = new Services(db);

        var result = await new MeRepository(s.Ctx, s.Notifications).FirstTimeUpdateUserInfoAsync(s.User(user), Update("taken_name"));

        Assert.Null(result);
        using var ctx = db.NewContext();
        Assert.Equal(0, await ctx.UserProfiles.CountAsync());
        Assert.Equal("random123abc", (await ctx.AppUsers.AsNoTracking().SingleAsync(u => u.Id == user.Id)).AccountId);
    }

    [Theory]
    [InlineData("search")]
    [InlineData("Admin")]
    [InlineData("SYSTEM")]
    public async Task Reserved_account_ids_are_rejected_regardless_of_case(string reserved)
    {
        using var db = new TestDb();
        var user = db.AddUser("random123abc");
        using var s = new Services(db);

        var ex = await Assert.ThrowsAsync<BadRequestException>(() =>
            new MeRepository(s.Ctx, s.Notifications).FirstTimeUpdateUserInfoAsync(s.User(user), Update(reserved)));
        Assert.Equal(ErrorCodes.AccountIdReserved, ex.Code);
    }

    [Fact]
    public async Task After_setup_the_account_id_is_locked_but_the_profile_can_still_change()
    {
        using var db = new TestDb();
        var user = db.AddUser("alice_01", withProfile: true);
        using var s = new Services(db);
        var repo = new MeRepository(s.Ctx, s.Notifications);

        var locked = await Assert.ThrowsAsync<ConflictException>(() => repo.UpdateUserInfoAsync(s.User(user), Update("alice_02")));
        Assert.Equal(ErrorCodes.AccountIdLocked, locked.Code);

        var updated = await repo.UpdateUserInfoAsync(s.User(user), Update("alice_01", "New Name", "new_ig"));
        Assert.Equal("New Name", updated!.UserProfile!.DisplayName);
        Assert.Equal("new_ig", updated.InstagramAccount);
    }

    // ===== 追蹤 =====

    [Fact]
    public async Task Following_updates_both_counters_and_notifies_the_followed_user_once()
    {
        using var db = new TestDb();
        var a = db.AddUser(withProfile: true); var b = db.AddUser(withProfile: true);
        using var s = new Services(db);
        var repo = new MeRepository(s.Ctx, s.Notifications);

        await repo.FollowByUserIdAsync(s.User(a), b.AccountId);
        using var again = new Services(db);
        await new MeRepository(again.Ctx, again.Notifications).FollowByUserIdAsync(again.User(a), b.AccountId);   // 重複追蹤：冪等

        using var ctx = db.NewContext();
        var profiles = await ctx.UserProfiles.AsNoTracking().ToDictionaryAsync(p => p.UserId);
        Assert.Equal(1, profiles[a.Id].FollowingCount);
        Assert.Equal(1, profiles[b.Id].FollowerCount);
        Assert.Equal(1, await ctx.UserFollows.CountAsync());
        Assert.Single(db.NotificationsFor(b, NotificationType.UserFollowed));
    }

    [Fact]
    public async Task Cannot_follow_yourself_or_a_missing_user_or_someone_without_a_profile()
    {
        using var db = new TestDb();
        var a = db.AddUser(withProfile: true);
        var noProfile = db.AddUser();
        using var s = new Services(db);
        var repo = new MeRepository(s.Ctx, s.Notifications);

        Assert.Equal(ErrorCodes.CannotFollowSelf, (await Assert.ThrowsAsync<ConflictException>(() => repo.FollowByUserIdAsync(s.User(a), a.AccountId))).Code);
        Assert.Equal(ErrorCodes.UserNotFound, (await Assert.ThrowsAsync<NotFoundException>(() => repo.FollowByUserIdAsync(s.User(a), "nobody"))).Code);
        Assert.Equal(ErrorCodes.ProfileRequired, (await Assert.ThrowsAsync<ConflictException>(() => repo.FollowByUserIdAsync(s.User(a), noProfile.AccountId))).Code);
    }

    [Fact]
    public async Task Unfollowing_reverses_the_counters_and_never_goes_negative()
    {
        using var db = new TestDb();
        var a = db.AddUser(withProfile: true); var b = db.AddUser(withProfile: true);
        using (var s = new Services(db)) await new MeRepository(s.Ctx, s.Notifications).FollowByUserIdAsync(s.User(a), b.AccountId);

        using (var s = new Services(db)) await new MeRepository(s.Ctx, s.Notifications).UnfollowByUserIdAsync(s.User(a), b.AccountId);

        using var ctx = db.NewContext();
        Assert.All(await ctx.UserProfiles.AsNoTracking().ToListAsync(), p => { Assert.Equal(0, p.FollowerCount); Assert.Equal(0, p.FollowingCount); });
        Assert.Empty(ctx.UserFollows);

        using var again = new Services(db);
        var ex = await Assert.ThrowsAsync<NotFoundException>(() => new MeRepository(again.Ctx, again.Notifications).UnfollowByUserIdAsync(again.User(a), b.AccountId));
        Assert.Equal(ErrorCodes.FollowNotFound, ex.Code);
    }

    [Fact]
    public async Task Refollowing_after_unfollowing_does_not_notify_again()
    {
        using var db = new TestDb();
        var a = db.AddUser(withProfile: true); var b = db.AddUser(withProfile: true);
        for (var i = 0; i < 2; i++)
        {
            using (var s = new Services(db)) await new MeRepository(s.Ctx, s.Notifications).FollowByUserIdAsync(s.User(a), b.AccountId);
            using (var s = new Services(db)) await new MeRepository(s.Ctx, s.Notifications).UnfollowByUserIdAsync(s.User(a), b.AccountId);
        }

        Assert.Single(db.NotificationsFor(b, NotificationType.UserFollowed));   // 不會洗版
    }

    [Fact]
    public async Task Follower_and_following_lists_work_and_reject_unknown_accounts()
    {
        using var db = new TestDb();
        var a = db.AddUser(withProfile: true); var b = db.AddUser(withProfile: true);
        using (var s = new Services(db)) await new MeRepository(s.Ctx, s.Notifications).FollowByUserIdAsync(s.User(a), b.AccountId);
        using var q = new Services(db);
        var repo = new UserRepository(q.Ctx);

        Assert.Equal(a.AccountId, Assert.Single(await repo.GetAllFollowersAsync(b.AccountId)).FollowerAccountId);
        Assert.Equal(b.AccountId, Assert.Single(await repo.GetAllFollowingsAsync(a.AccountId)).FollowedAccountId);
        Assert.Empty(await repo.GetAllFollowersAsync(a.AccountId));
        await Assert.ThrowsAsync<NotFoundException>(() => repo.GetAllFollowersAsync("nobody"));
    }

    // ===== 公開資料與聯絡方式 =====

    private static AppUser WithContacts(TestDb db, string id)
    {
        var u = TestDb.NewUser(id);
        u.InstagramAccount = $"{id}_ig"; u.ThreadsAccount = $"{id}_threads";
        u.UserProfile = new UserProfile { DisplayName = id, UserId = u.Id };
        using var ctx = db.NewContext();
        ctx.AppUsers.Add(u); ctx.SaveChanges();
        return u;
    }

    [Fact]
    public async Task Contacts_are_hidden_from_anonymous_visitors_and_strangers()
    {
        using var db = new TestDb();
        var target = WithContacts(db, "target");
        var stranger = db.AddUser();
        using var s = new Services(db);
        var repo = new UserRepository(s.Ctx);

        var anon = await repo.GetPublicUserAsync("target", null);
        var asStranger = await repo.GetPublicUserAsync("target", s.User(stranger));

        Assert.Null(anon.InstagramAccount); Assert.Null(anon.ThreadsAccount);
        Assert.Null(asStranger.InstagramAccount); Assert.Null(asStranger.ThreadsAccount);
        Assert.Equal("target", anon.AccountId);
    }

    [Fact]
    public async Task Users_always_see_their_own_contacts()
    {
        using var db = new TestDb();
        var me = WithContacts(db, "me_user");
        using var s = new Services(db);

        var dto = await new UserRepository(s.Ctx).GetPublicUserAsync("me_user", s.User(me));

        Assert.Equal("me_user_ig", dto.InstagramAccount);
        Assert.Equal("me_user_threads", dto.ThreadsAccount);
    }

    [Fact]
    public async Task A_contact_grant_reveals_contacts_to_both_sides_with_their_latest_values()
    {
        using var db = new TestDb();
        var seller = WithContacts(db, "seller_x"); var buyer = WithContacts(db, "buyer_x");
        using (var ctx = db.NewContext())
        {
            var (a, b) = ContactGrant.Order(seller.Id, buyer.Id);
            ctx.ContactGrants.Add(new ContactGrant { UserAId = a, UserBId = b });
            ctx.SaveChanges();
        }
        using (var ctx = db.NewContext())     // 賣家事後改了自己的 IG：對方看到的是最新值，不是快照
            await ctx.AppUsers.Where(u => u.Id == seller.Id).ExecuteUpdateAsync(u => u.SetProperty(x => x.InstagramAccount, "changed_ig"));
        using var s = new Services(db);
        var repo = new UserRepository(s.Ctx);

        var sellerSeenByBuyer = await repo.GetPublicUserAsync("seller_x", s.User(buyer));
        var buyerSeenBySeller = await repo.GetPublicUserAsync("buyer_x", s.User(seller));

        Assert.Equal("changed_ig", sellerSeenByBuyer.InstagramAccount);
        Assert.Equal("seller_x_threads", sellerSeenByBuyer.ThreadsAccount);
        Assert.Equal("buyer_x_ig", buyerSeenBySeller.InstagramAccount);
    }

    [Fact]
    public async Task A_contact_grant_between_two_other_people_reveals_nothing()
    {
        using var db = new TestDb();
        var target = WithContacts(db, "target");
        var partner = db.AddUser(); var outsider = db.AddUser();
        using (var ctx = db.NewContext())
        {
            var (a, b) = ContactGrant.Order(target.Id, partner.Id);
            ctx.ContactGrants.Add(new ContactGrant { UserAId = a, UserBId = b });
            ctx.SaveChanges();
        }
        using var s = new Services(db);

        var dto = await new UserRepository(s.Ctx).GetPublicUserAsync("target", s.User(outsider));

        Assert.Null(dto.InstagramAccount);
    }

    [Fact]
    public async Task Public_profile_reports_whether_the_viewer_follows_and_never_exposes_email()
    {
        using var db = new TestDb();
        var a = db.AddUser(withProfile: true); var b = db.AddUser(withProfile: true);
        using (var s = new Services(db)) await new MeRepository(s.Ctx, s.Notifications).FollowByUserIdAsync(s.User(a), b.AccountId);
        using var q = new Services(db);
        var repo = new UserRepository(q.Ctx);

        Assert.True((await repo.GetPublicUserAsync(b.AccountId, q.User(a))).IsFollowing);
        Assert.False((await repo.GetPublicUserAsync(b.AccountId, q.User(b))).IsFollowing);
        Assert.False((await repo.GetPublicUserAsync(b.AccountId, null)).IsFollowing);
        Assert.DoesNotContain(typeof(PublicUserDto).GetProperties(), p => p.Name.Contains("Email", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(typeof(UserSearchResultDto).GetProperties(), p => p.Name.Contains("Email", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Public_profile_of_an_unknown_account_is_not_found()
    {
        using var db = new TestDb();
        using var s = new Services(db);
        await Assert.ThrowsAsync<NotFoundException>(() => new UserRepository(s.Ctx).GetPublicUserAsync("nobody", null));
    }

    // ===== 搜尋的輸入檢查（比對本身是 Postgres 的 ILike，只能在真資料庫驗證） =====

    [Fact]
    public async Task User_search_validates_input_before_hitting_the_database()
    {
        using var db = new TestDb();
        using var s = new Services(db);
        var repo = new UserRepository(s.Ctx);

        Assert.Empty(await repo.SearchUsersAsync("   ", 1, 20, null));
        Assert.Empty(await repo.SearchUsersAsync("", 1, 20, null));
        var ex = await Assert.ThrowsAsync<BadRequestException>(() => repo.SearchUsersAsync(new string('a', UserRepository.MaxSearchLength + 1), 1, 20, null));
        Assert.Equal(ErrorCodes.ValidationError, ex.Code);
    }
}
