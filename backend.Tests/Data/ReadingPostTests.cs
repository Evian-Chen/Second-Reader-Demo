using backend.Dto.ReadingPost;
using backend.Exceptions;
using backend.Model;
using backend.Repository;
using backend.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace backend.Tests.Data;

public class ReadingPostTests
{
    private static CreateReadingPostDto Dto(string title = "Title", string content = "Body", int rating = 4, Guid? bookId = null)
        => new() { Title = title, Content = content, Rating = rating, BookId = bookId };

    private static ReadingPostRepository Repo(Services s, Interface.IMeNotificationRepository? notifications = null)
        => new(s.Ctx, notifications ?? new RecordingNotifications());

    // ===== 建立 / 修改 / 刪除 =====

    [Fact]
    public async Task Creating_a_post_trims_text_and_sets_server_side_fields()
    {
        using var db = new TestDb();
        var author = db.AddUser();
        using var s = new Services(db);

        var post = await Repo(s).CreatePostAsync(Dto("  Hello  ", "  World  "), s.User(author));

        Assert.Equal("Hello", post.Title);
        Assert.Equal("World", post.Content);
        Assert.Equal(author.AccountId, post.AccountId);
        Assert.Equal(0, post.Likes);
        Assert.False(post.LikedByMe);
        Assert.Equal(post.CreatedAt, post.UpdatedAt);
    }

    [Fact]
    public async Task A_post_can_reference_a_catalog_book_and_exposes_it()
    {
        using var db = new TestDb();
        var author = db.AddUser();
        var book = db.AddBook(title: "Dune", isbn: "9780441013593");
        using var s = new Services(db);

        var post = await Repo(s).CreatePostAsync(Dto(bookId: book.Id), s.User(author));

        Assert.Equal(book.Id, post.BookId);
        Assert.Equal("Dune", post.Book!.Title);
        Assert.Equal("9780441013593", post.Book.ISBN);
    }

    [Fact]
    public async Task Referencing_a_missing_book_is_not_found_and_creates_nothing()
    {
        using var db = new TestDb();
        var author = db.AddUser();
        using var s = new Services(db);

        var ex = await Assert.ThrowsAsync<NotFoundException>(() => Repo(s).CreatePostAsync(Dto(bookId: Guid.NewGuid()), s.User(author)));
        Assert.Equal(ErrorCodes.BookNotFound, ex.Code);
        using var ctx = db.NewContext();
        Assert.Empty(ctx.ReadingPosts);
    }

    [Fact]
    public async Task Updating_overwrites_the_post_and_removes_the_book_link_when_none_is_given()
    {
        using var db = new TestDb();
        var author = db.AddUser();
        var book = db.AddBook();
        using var create = new Services(db);
        var created = await Repo(create).CreatePostAsync(Dto(bookId: book.Id), create.User(author));
        using var s = new Services(db);

        var updated = await Repo(s).UpdatePostByIdAsync(created.Id, Dto("New title", "New body", 2), s.User(author));

        Assert.Equal("New title", updated!.Title);
        Assert.Equal(2, updated.Rating);
        Assert.Null(updated.BookId);
        Assert.Null(updated.Book);
    }

    [Fact]
    public async Task Update_time_is_set_by_the_server_not_by_the_client()
    {
        using var db = new TestDb();
        var author = db.AddUser();
        using var create = new Services(db);
        var created = await Repo(create).CreatePostAsync(Dto(), create.User(author));
        using var s = new Services(db);
        var dto = Dto();
        dto.UpdatedAt = new DateTime(2001, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        var updated = await Repo(s).UpdatePostByIdAsync(created.Id, dto, s.User(author));

        Assert.True(updated!.UpdatedAt > dto.UpdatedAt);
    }

    [Fact]
    public async Task Only_the_author_can_update_or_delete_a_post()
    {
        using var db = new TestDb();
        var author = db.AddUser(); var other = db.AddUser();
        using var create = new Services(db);
        var created = await Repo(create).CreatePostAsync(Dto(), create.User(author));
        using var s = new Services(db);

        var update = await Assert.ThrowsAsync<ForbiddenException>(() => Repo(s).UpdatePostByIdAsync(created.Id, Dto("hack"), s.User(other)));
        var delete = await Assert.ThrowsAsync<ForbiddenException>(() => Repo(s).DeletePostByIdAsync(created.Id, s.User(other)));

        Assert.Equal(ErrorCodes.PostNotOwner, update.Code);
        Assert.Equal(ErrorCodes.PostNotOwner, delete.Code);
        using var ctx = db.NewContext();
        Assert.Equal("Title", (await ctx.ReadingPosts.AsNoTracking().SingleAsync()).Title);
    }

    [Fact]
    public async Task Missing_posts_return_null_or_false_instead_of_failing()
    {
        using var db = new TestDb();
        var user = db.AddUser();
        using var s = new Services(db);
        var repo = Repo(s);

        Assert.Null(await repo.UpdatePostByIdAsync(Guid.NewGuid(), Dto(), s.User(user)));
        Assert.False(await repo.DeletePostByIdAsync(Guid.NewGuid(), s.User(user)));
        Assert.Null(await repo.GetPostByIdAsync(Guid.NewGuid(), null));
        Assert.Null(await repo.LikePostAsync(Guid.NewGuid(), s.User(user)));
        Assert.Null(await repo.UnlikePostAsync(Guid.NewGuid(), s.User(user)));
    }

    [Fact]
    public async Task Deleting_a_post_removes_its_likes_and_comments()
    {
        using var db = new TestDb();
        var author = db.AddUser(); var fan = db.AddUser();
        using var create = new Services(db);
        var created = await Repo(create).CreatePostAsync(Dto(), create.User(author));
        using (var s = new Services(db)) await Repo(s).LikePostAsync(created.Id, s.User(fan));
        using (var ctx = db.NewContext())
        {
            ctx.Comments.Add(new Comment { Id = Guid.NewGuid(), PostId = created.Id, RootId = Guid.NewGuid(), AuthorId = fan.Id, AuthorAccountId = fan.AccountId, Content = "c" });
            ctx.SaveChanges();
        }

        using var del = new Services(db);
        Assert.True(await Repo(del).DeletePostByIdAsync(created.Id, del.User(author)));

        using var check = db.NewContext();
        Assert.Empty(check.ReadingPosts);
        Assert.Empty(check.PostLikes);
        Assert.Empty(check.Comments);
    }

    // ===== 按讚 =====

    [Fact]
    public async Task Liking_adds_one_like_and_is_idempotent()
    {
        using var db = new TestDb();
        var author = db.AddUser(); var fan = db.AddUser();
        using var create = new Services(db);
        var post = await Repo(create).CreatePostAsync(Dto(), create.User(author));

        using var s1 = new Services(db);
        var first = await Repo(s1).LikePostAsync(post.Id, s1.User(fan));
        using var s2 = new Services(db);
        var second = await Repo(s2).LikePostAsync(post.Id, s2.User(fan));

        Assert.Equal(1, first!.Likes);
        Assert.True(first.LikedByMe);
        Assert.Equal(1, second!.Likes);       // 第二次不會變成 2
        using var ctx = db.NewContext();
        Assert.Equal(1, await ctx.PostLikes.CountAsync());
    }

    [Fact]
    public async Task Likes_from_different_users_add_up_and_each_sees_their_own_flag()
    {
        using var db = new TestDb();
        var author = db.AddUser(); var a = db.AddUser(); var b = db.AddUser();
        using var create = new Services(db);
        var post = await Repo(create).CreatePostAsync(Dto(), create.User(author));

        using (var s = new Services(db)) await Repo(s).LikePostAsync(post.Id, s.User(a));
        using (var s = new Services(db)) await Repo(s).LikePostAsync(post.Id, s.User(b));

        using var read = new Services(db);
        var repo = Repo(read);
        var asA = await repo.GetPostByIdAsync(post.Id, read.User(a));
        var asAuthor = await repo.GetPostByIdAsync(post.Id, read.User(author));
        var anonymous = await repo.GetPostByIdAsync(post.Id, null);

        Assert.Equal(2, asA!.Likes);
        Assert.True(asA.LikedByMe);
        Assert.False(asAuthor!.LikedByMe);
        Assert.False(anonymous!.LikedByMe);
    }

    [Fact]
    public async Task Unliking_removes_the_like_and_never_goes_below_zero()
    {
        using var db = new TestDb();
        var author = db.AddUser(); var fan = db.AddUser();
        using var create = new Services(db);
        var post = await Repo(create).CreatePostAsync(Dto(), create.User(author));
        using (var s = new Services(db)) await Repo(s).LikePostAsync(post.Id, s.User(fan));

        using var s1 = new Services(db);
        var once = await Repo(s1).UnlikePostAsync(post.Id, s1.User(fan));
        using var s2 = new Services(db);
        var twice = await Repo(s2).UnlikePostAsync(post.Id, s2.User(fan));

        Assert.Equal(0, once!.Likes);
        Assert.False(once.LikedByMe);
        Assert.Equal(0, twice!.Likes);
    }

    [Fact]
    public async Task Unliking_without_ever_liking_does_not_touch_the_counter_of_others_likes()
    {
        using var db = new TestDb();
        var author = db.AddUser(); var fan = db.AddUser(); var stranger = db.AddUser();
        using var create = new Services(db);
        var post = await Repo(create).CreatePostAsync(Dto(), create.User(author));
        using (var s = new Services(db)) await Repo(s).LikePostAsync(post.Id, s.User(fan));

        using var un = new Services(db);
        var result = await Repo(un).UnlikePostAsync(post.Id, un.User(stranger));

        Assert.Equal(1, result!.Likes);
    }

    [Fact]
    public async Task The_author_is_notified_only_when_a_like_is_really_added()
    {
        using var db = new TestDb();
        var author = db.AddUser(); var fan = db.AddUser();
        using var create = new Services(db);
        var post = await Repo(create).CreatePostAsync(Dto(), create.User(author));
        var notes = new RecordingNotifications();

        using (var s = new Services(db)) await Repo(s, notes).LikePostAsync(post.Id, s.User(fan));
        using (var s = new Services(db)) await Repo(s, notes).LikePostAsync(post.Id, s.User(fan));   // 重複按讚：不通知
        using (var s = new Services(db)) await Repo(s, notes).UnlikePostAsync(post.Id, s.User(fan)); // 取消：不通知

        var call = Assert.Single(notes.Likes);
        Assert.Equal(fan.Id, call.Liker.Id);
        Assert.Equal(post.Id, call.PostId);
    }

    // ===== 列表 =====

    [Fact]
    public async Task Listing_is_newest_first_paged_and_filterable_by_author_and_book()
    {
        using var db = new TestDb();
        var a = db.AddUser(); var b = db.AddUser();
        var book = db.AddBook();
        var ids = new List<Guid>();
        using (var ctx = db.NewContext())
        {
            for (var i = 0; i < 5; i++)
            {
                var p = new ReadingPost
                {
                    Title = $"p{i}", Content = "c", Rating = 3,
                    AuthorId = i % 2 == 0 ? a.Id : b.Id,
                    BookId = i == 1 ? book.Id : null,
                    CreatedAt = Services.Start.UtcDateTime.AddMinutes(i),
                };
                ctx.ReadingPosts.Add(p); ids.Add(p.Id);
            }
            ctx.SaveChanges();
        }
        using var s = new Services(db);
        var repo = Repo(s);

        var all = await repo.GetAllAsync(1, 3, null);
        var rest = await repo.GetAllAsync(2, 3, null);
        Assert.Equal(["p4", "p3", "p2"], all.Select(p => p.Title));
        Assert.Equal(["p1", "p0"], rest.Select(p => p.Title));

        Assert.Equal(["p4", "p2", "p0"], (await repo.GetAllByAccountIdAsync(a.AccountId, 1, 10, null)).Select(p => p.Title));
        Assert.Equal(["p1"], (await repo.GetByBookIdAsync(book.Id, 1, 10, null)).Select(p => p.Title));
        Assert.Empty(await repo.GetAllByAccountIdAsync("nobody", 1, 10, null));
    }

    [Fact]
    public async Task Search_with_a_blank_keyword_returns_an_empty_list_without_querying()
    {
        using var db = new TestDb();
        using var s = new Services(db);
        Assert.Empty(await Repo(s).SearchByKeyWordsAsync("   ", 1, 10, null));
    }
}
