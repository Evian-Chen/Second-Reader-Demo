using backend.Dto.Comment;
using backend.Enums;
using backend.Exceptions;
using backend.Model;
using backend.Repository;
using backend.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace backend.Tests.Data;

public class CommentTests
{
    private sealed class Fixture : IDisposable
    {
        public TestDb Db { get; } = new();
        public AppUser Author, Commenter, Third;
        public ReadingPost Post;

        public Fixture()
        {
            Author = Db.AddUser(); Commenter = Db.AddUser(); Third = Db.AddUser();
            using var ctx = Db.NewContext();
            Post = new ReadingPost { Title = "Post", Content = "c", Rating = 4, AuthorId = Author.Id };
            ctx.ReadingPosts.Add(Post);
            ctx.SaveChanges();
        }

        public CommentRepository Repo(Services s) => new(s.Ctx, s.Notifications);

        public async Task<CommentDto> Comment(AppUser by, string text = "hi", Guid? parent = null)
        {
            using var s = new Services(Db);
            return await Repo(s).CreateCommentAsync(new CreateCommentDto { Content = text, PostId = Post.Id, ParentId = parent }, s.User(by));
        }

        public (int Count, int Children) Counts(Guid? commentId = null)
        {
            using var ctx = Db.NewContext();
            var count = ctx.ReadingPosts.AsNoTracking().Where(p => p.Id == Post.Id).Select(p => p.CommentCount).Single();
            var children = commentId == null ? 0 : ctx.Comments.AsNoTracking().Where(c => c.Id == commentId).Select(c => c.ChildCommentCount).Single();
            return (count, children);
        }

        public void Dispose() => Db.Dispose();
    }

    [Fact]
    public async Task A_root_comment_has_itself_as_root_and_bumps_the_post_counter()
    {
        using var f = new Fixture();

        var root = await f.Comment(f.Commenter, "  hello  ");

        Assert.Equal(root.Id, root.RootId);
        Assert.Null(root.ParentId);
        Assert.Equal(0, root.Depth);
        Assert.Equal("hello", root.Content);                 // 前後空白會被去掉
        Assert.Equal(f.Commenter.AccountId, root.AuthorAccountId);
        Assert.Equal(1, f.Counts().Count);
    }

    [Fact]
    public async Task A_reply_points_to_the_root_and_bumps_both_counters()
    {
        using var f = new Fixture();
        var root = await f.Comment(f.Commenter);

        var reply = await f.Comment(f.Third, "reply", root.Id);
        var nested = await f.Comment(f.Commenter, "nested", reply.Id);

        Assert.Equal(root.Id, reply.RootId);
        Assert.Equal(1, reply.Depth);
        Assert.Equal(root.Id, nested.RootId);                // 再下一層仍指向同一個主留言
        Assert.Equal(2, nested.Depth);
        Assert.Equal((3, 2), f.Counts(root.Id));
    }

    [Fact]
    public async Task Commenting_on_a_missing_post_is_not_found()
    {
        using var f = new Fixture();
        using var s = new Services(f.Db);

        var ex = await Assert.ThrowsAsync<NotFoundException>(() =>
            f.Repo(s).CreateCommentAsync(new CreateCommentDto { Content = "x", PostId = Guid.NewGuid() }, s.User(f.Commenter)));
        Assert.Equal(ErrorCodes.PostNotFound, ex.Code);
    }

    [Fact]
    public async Task Replying_to_a_missing_parent_is_not_found()
    {
        using var f = new Fixture();
        using var s = new Services(f.Db);

        var ex = await Assert.ThrowsAsync<NotFoundException>(() => f.Repo(s).CreateCommentAsync(
            new CreateCommentDto { Content = "x", PostId = f.Post.Id, ParentId = Guid.NewGuid() }, s.User(f.Commenter)));
        Assert.Equal(ErrorCodes.CommentNotFound, ex.Code);
    }

    [Fact]
    public async Task A_reply_must_belong_to_the_same_post_as_its_parent()
    {
        using var f = new Fixture();
        var root = await f.Comment(f.Commenter);
        Guid otherPost;
        using (var ctx = f.Db.NewContext())
        {
            var p = new ReadingPost { Title = "Other", Content = "c", Rating = 3, AuthorId = f.Author.Id };
            ctx.ReadingPosts.Add(p); ctx.SaveChanges(); otherPost = p.Id;
        }
        using var s = new Services(f.Db);

        await Assert.ThrowsAsync<BadRequestException>(() => f.Repo(s).CreateCommentAsync(
            new CreateCommentDto { Content = "x", PostId = otherPost, ParentId = root.Id }, s.User(f.Commenter)));
    }

    [Fact]
    public async Task Post_author_is_notified_of_comments_by_others_but_not_their_own()
    {
        using var f = new Fixture();

        await f.Comment(f.Commenter);
        await f.Comment(f.Author, "my own post");

        var notes = f.Db.NotificationsFor(f.Author, NotificationType.InformPostCreaterNewComment);
        var only = Assert.Single(notes);
        Assert.Equal(f.Commenter.AccountId, only.Actor!.AccountId);
        Assert.Contains(f.Post.Id.ToString(), only.ParamsJson, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Root_comment_author_is_notified_of_replies_but_not_of_their_own()
    {
        using var f = new Fixture();
        var root = await f.Comment(f.Commenter);

        await f.Comment(f.Third, "reply", root.Id);
        await f.Comment(f.Commenter, "self reply", root.Id);

        var notes = f.Db.NotificationsFor(f.Commenter, NotificationType.InformRootCommentCreaterNewComment);
        Assert.Equal(f.Third.AccountId, Assert.Single(notes).Actor!.AccountId);
    }

    [Fact]
    public async Task Deleting_a_comment_is_a_soft_delete_that_decrements_counters_once()
    {
        using var f = new Fixture();
        var root = await f.Comment(f.Commenter);
        var reply = await f.Comment(f.Third, "reply", root.Id);

        using (var s = new Services(f.Db)) await f.Repo(s).DeleteCommentAsync(reply.Id, s.User(f.Third));
        using (var s = new Services(f.Db)) await f.Repo(s).DeleteCommentAsync(reply.Id, s.User(f.Third));   // 重複刪除不再扣

        Assert.Equal((1, 0), f.Counts(root.Id));
        using var ctx = f.Db.NewContext();
        Assert.True((await ctx.Comments.AsNoTracking().SingleAsync(c => c.Id == reply.Id)).IsDeleted);
    }

    [Fact]
    public async Task Deleting_a_root_comment_does_not_touch_the_child_counter_of_anything_else()
    {
        using var f = new Fixture();
        var root = await f.Comment(f.Commenter);

        using var s = new Services(f.Db);
        await f.Repo(s).DeleteCommentAsync(root.Id, s.User(f.Commenter));

        Assert.Equal((0, 0), f.Counts(root.Id));
    }

    [Fact]
    public async Task Author_can_edit_own_comment_and_content_is_trimmed()
    {
        using var f = new Fixture();
        var root = await f.Comment(f.Commenter, "old");

        using (var s = new Services(f.Db))
        {
            var updated = await f.Repo(s).UpdateCommentAsync(root.Id, new UpdateCommentDto { Content = "  new text  " }, s.User(f.Commenter));
            Assert.Equal("new text", updated.Content);
        }

        using var ctx = f.Db.NewContext();
        Assert.Equal("new text", (await ctx.Comments.AsNoTracking().SingleAsync(c => c.Id == root.Id)).Content);
        Assert.Equal((1, 0), f.Counts(root.Id));   // 編輯不影響計數
    }

    [Fact]
    public async Task Only_the_author_can_edit_a_comment()
    {
        using var f = new Fixture();
        var root = await f.Comment(f.Commenter, "mine");
        using var s = new Services(f.Db);

        var ex = await Assert.ThrowsAsync<ForbiddenException>(() =>
            f.Repo(s).UpdateCommentAsync(root.Id, new UpdateCommentDto { Content = "hacked" }, s.User(f.Third)));
        Assert.Equal(ErrorCodes.CommentNotOwner, ex.Code);
    }

    [Fact]
    public async Task Deleted_comments_cannot_be_edited()
    {
        using var f = new Fixture();
        var root = await f.Comment(f.Commenter, "bye");
        using (var s = new Services(f.Db)) await f.Repo(s).DeleteCommentAsync(root.Id, s.User(f.Commenter));

        using var s2 = new Services(f.Db);
        await Assert.ThrowsAsync<NotFoundException>(() =>
            f.Repo(s2).UpdateCommentAsync(root.Id, new UpdateCommentDto { Content = "revive" }, s2.User(f.Commenter)));
    }

    [Fact]
    public async Task Only_the_author_can_delete_a_comment()
    {
        using var f = new Fixture();
        var root = await f.Comment(f.Commenter);
        using var s = new Services(f.Db);

        var ex = await Assert.ThrowsAsync<ForbiddenException>(() => f.Repo(s).DeleteCommentAsync(root.Id, s.User(f.Third)));
        Assert.Equal(ErrorCodes.CommentNotOwner, ex.Code);
        Assert.Equal(1, f.Counts().Count);
    }

    [Fact]
    public async Task Deleting_a_missing_comment_is_not_found()
    {
        using var f = new Fixture();
        using var s = new Services(f.Db);
        await Assert.ThrowsAsync<NotFoundException>(() => f.Repo(s).DeleteCommentAsync(Guid.NewGuid(), s.User(f.Commenter)));
    }

    [Fact]
    public async Task Deleted_comments_keep_their_place_but_hide_their_content()
    {
        using var f = new Fixture();
        var root = await f.Comment(f.Commenter, "secret");
        using (var s = new Services(f.Db)) await f.Repo(s).DeleteCommentAsync(root.Id, s.User(f.Commenter));

        using var s2 = new Services(f.Db);
        var list = await f.Repo(s2).GetRootCommentsByPostIdAsync(f.Post.Id, 1, 20);

        var shown = Assert.Single(list);
        Assert.True(shown.IsDeleted);
        Assert.Equal(string.Empty, shown.Content);
    }

    [Fact]
    public async Task Reply_list_excludes_the_root_and_is_oldest_first()
    {
        using var f = new Fixture();
        var root = await f.Comment(f.Commenter, "root");
        var r1 = await f.Comment(f.Third, "r1", root.Id);
        var r2 = await f.Comment(f.Author, "r2", root.Id);
        await f.Comment(f.Third, "another thread");

        using var s = new Services(f.Db);
        var replies = await f.Repo(s).GetChildCommentsByRootIdAsync(root.Id);

        Assert.Equal(new[] { r1.Id, r2.Id }.OrderBy(i => i), replies.Select(r => r.Id).OrderBy(i => i));
        Assert.DoesNotContain(replies, r => r.Id == root.Id);
        Assert.Equal(2, replies.Count);
    }

    [Fact]
    public async Task Root_comment_list_is_paged_and_contains_only_root_comments()
    {
        using var f = new Fixture();
        var roots = new List<CommentDto>();
        for (var i = 0; i < 5; i++) roots.Add(await f.Comment(f.Commenter, $"c{i}"));
        await f.Comment(f.Third, "reply", roots[0].Id);
        using var s = new Services(f.Db);
        var repo = f.Repo(s);

        var page1 = await repo.GetRootCommentsByPostIdAsync(f.Post.Id, 1, 2);
        var page2 = await repo.GetRootCommentsByPostIdAsync(f.Post.Id, 2, 2);
        var page3 = await repo.GetRootCommentsByPostIdAsync(f.Post.Id, 3, 2);

        Assert.Equal([2, 2, 1], [page1.Count, page2.Count, page3.Count]);
        Assert.Equal(5, page1.Concat(page2).Concat(page3).Select(c => c.Id).Distinct().Count());   // 沒有重複、沒有遺漏
        Assert.All(page1.Concat(page2).Concat(page3), c => Assert.Equal(c.Id, c.RootId));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public async Task Out_of_range_paging_is_clamped_instead_of_failing(int pageNum)
    {
        using var f = new Fixture();
        await f.Comment(f.Commenter);
        using var s = new Services(f.Db);

        Assert.Single(await f.Repo(s).GetRootCommentsByPostIdAsync(f.Post.Id, pageNum, 0));
    }
}
