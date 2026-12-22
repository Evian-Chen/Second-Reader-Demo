using backend.Enums;
using backend.Model;
using backend.Repository;
using backend.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace backend.Tests.Data;

public class Phase10Tests
{
    private static void Seed(TestDb db, params object[] rows)
    {
        using var ctx = db.NewContext();
        ctx.AddRange(rows);
        ctx.SaveChanges();
    }

    private static ReadingPost Post(AppUser author, Guid? bookId = null) => new()
    {
        AuthorId = author.Id, Title = "T", Content = "C", Rating = 4, BookId = bookId,
    };

    [Fact]
    public async Task Public_profile_counts_posts_and_follows_even_without_a_profile_row()
    {
        using var db = new TestDb();
        var alice = db.AddUser();
        var bob = db.AddUser(withProfile: true);
        Seed(db, Post(alice), Post(alice), new UserFollow { FollowerId = bob.Id, FollowedId = alice.Id });
        using var s = new Services(db);

        var dto = await new UserRepository(s.Ctx).GetPublicUserAsync(alice.AccountId, null);

        Assert.Equal((2, 1, 0), (dto.PostCount, dto.FollowerCount, dto.FollowingCount));
    }

    [Fact]
    public async Task Follower_list_is_paged_and_carries_display_names()
    {
        using var db = new TestDb();
        var star = db.AddUser();
        var fans = Enumerable.Range(0, 3).Select(_ => db.AddUser(withProfile: true)).ToList();
        Seed(db, fans.Select(f => (object)new UserFollow { FollowerId = f.Id, FollowedId = star.Id }).ToArray());
        using var s = new Services(db);
        var repo = new UserRepository(s.Ctx);

        var first = await repo.GetAllFollowersAsync(star.AccountId, 1, 2);
        var second = await repo.GetAllFollowersAsync(star.AccountId, 2, 2);

        Assert.Equal(2, first.Count);
        Assert.Single(second);
        Assert.Equal(3, first.Concat(second).Select(f => f.FollowerId).Distinct().Count());
        Assert.All(first, f => Assert.Equal(f.FollowerAccountId, f.FollowerDisplayName));
    }

    [Fact]
    public async Task Posts_report_saved_state_and_how_many_copies_of_the_book_are_listed()
    {
        using var db = new TestDb();
        var author = db.AddUser();
        var reader = db.AddUser();
        var book = db.AddBook();
        db.AddUserBook(author, book);
        db.AddUserBook(reader, book, UserBookStatus.Drafted);
        var post = Post(author, book.Id);
        Seed(db, post);
        Seed(db, new SavedPosts { UserId = reader.Id, PostId = post.Id });
        using var s = new Services(db);

        var saved = await new MeSavedRepository(s.Ctx).GetAllSavedPostsAsync(s.User(reader));
        var asGuest = await new ReadingPostRepository(s.Ctx, new RecordingNotifications()).GetPostByIdAsync(post.Id, null);

        var item = Assert.Single(saved).Post;
        Assert.True(item.SavedByMe);
        Assert.Equal(1, item.Book!.ListedCount);
        Assert.False(asGuest!.SavedByMe);
    }

    [Fact]
    public async Task Order_contacts_appear_for_both_sides_only_after_a_grant()
    {
        using var db = new TestDb();
        var seller = db.AddUser();
        var buyer = db.AddUser();
        var copy = db.AddUserBook(seller, status: UserBookStatus.WaitForConfirmation);
        var order = new Order { BuyerId = buyer.Id };
        order.OrderItems.Add(new OrderItem
        {
            UserBookId = copy.Id, SellerId = seller.Id, SellerAccountIdSnapshot = seller.AccountId,
            BookTitleSnapshot = "B", BookIsbnSnapshot = "9780000000001", BookAuthorSnapshot = "A",
        });
        Seed(db, order);

        using (var s = new Services(db))
        {
            var before = await s.Orders.GetAllOrderAsync(s.User(buyer));
            Assert.Null(before[0].OrderItems[0].Contact);
        }

        var (a, b) = ContactGrant.Order(seller.Id, buyer.Id);
        Seed(db, new ContactGrant { UserAId = a, UserBId = b });

        using (var s = new Services(db))
        {
            var buys = await s.Orders.GetAllOrderAsync(s.User(buyer));
            var sales = await s.Sales.GetSaleItemsByStatusAsync(s.User(seller), null);
            Assert.Equal(seller.AccountId, buys[0].OrderItems[0].Contact!.AccountId);
            Assert.Equal(buyer.AccountId, Assert.Single(sales).Contact!.AccountId);
        }
    }
}
