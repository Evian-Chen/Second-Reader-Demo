using backend.Dto.Me;
using backend.Enums;
using backend.Exceptions;
using backend.Model;
using backend.Repository;
using backend.Tests.Support;
using backend.Util;
using Microsoft.AspNetCore.Http;

namespace backend.Tests.Data;

/// <summary>書況照片與頭像：權限、數量與格式限制、更換與刪除時不留下孤兒圖片。</summary>
public class ImageTests
{
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3];

    private static IFormFile File(byte[]? data = null) =>
        new FormFile(new MemoryStream(data ?? Jpeg), 0, (data ?? Jpeg).Length, "Image", "x.html") { Headers = new HeaderDictionary(), ContentType = "text/html" };

    private static async Task<List<Guid>> AddPhoto(TestDb db, UserBook ub, AppUser user, byte[]? data = null)
    {
        using var s = new Services(db);
        return await new ImageRepository(s.Ctx).AddBookPhotoAsync(ub.Id, s.User(user), File(data));
    }

    private static int Count(TestDb db)
    {
        using var ctx = db.NewContext();
        return ctx.Images.Count();
    }

    private static async Task<string> Code<T>(Func<Task> act) where T : AppException => (await Assert.ThrowsAsync<T>(act)).Code;

    [Fact]
    public async Task Photos_appear_in_order_on_the_detail_and_the_first_is_the_cover()
    {
        using var db = new TestDb();
        var seller = db.AddUser();
        var ub = db.AddUserBook(seller);
        await AddPhoto(db, ub, seller);
        await AddPhoto(db, ub, seller);
        var ids = await AddPhoto(db, ub, seller);

        using var s = new Services(db);
        var books = new BooksRepository(s.Ctx, s.Waitlist);
        var detail = (await books.GetDetailAsync(ub.Id, null))!;
        Assert.Equal(3, ids.Count);
        Assert.Equal(ids, detail.PhotoIds);
        Assert.Equal(ids[0], detail.Book.CoverImageId);
        Assert.Equal(ids[0], (await books.GetAllAsync(1, 10)).Single().CoverImageId);

        // 刪掉第一張後，第二張變成封面；再加的排在最後
        Assert.Equal(ids[1..], await new ImageRepository(s.Ctx).RemoveBookPhotoAsync(ub.Id, ids[0], s.User(seller)));
        var after = await AddPhoto(db, ub, seller);
        Assert.Equal(ids[1..], after[..2]);
    }

    [Fact]
    public async Task Saved_books_carry_the_cover()
    {
        using var db = new TestDb();
        var seller = db.AddUser(); var fan = db.AddUser();
        var ub = db.AddUserBook(seller);
        var ids = await AddPhoto(db, ub, seller);
        using var s = new Services(db);
        var saved = new MeSavedRepository(s.Ctx);
        await saved.SavedBookById(s.User(fan), ub.Id);

        var item = (await saved.GetAllSavedBooksAsync(fan)).Single();
        Assert.Equal((ub.Id, ids[0], seller.AccountId, fan.AccountId), (item.Book.UserBookId, item.Book.CoverImageId!.Value, item.Book.SellerAccountId, item.UserAccountId));
    }

    [Fact]
    public async Task A_fourth_photo_is_rejected()
    {
        using var db = new TestDb();
        var seller = db.AddUser();
        var ub = db.AddUserBook(seller);
        for (var i = 0; i < ImageRepository.MaxPhotosPerBook; i++) await AddPhoto(db, ub, seller);
        Assert.Equal(ErrorCodes.BookPhotoLimit, await Code<ConflictException>(() => AddPhoto(db, ub, seller)));
        Assert.Equal(ImageRepository.MaxPhotosPerBook, Count(db));
    }

    [Fact]
    public async Task Only_the_owner_can_add_or_remove_photos()
    {
        using var db = new TestDb();
        var seller = db.AddUser(); var other = db.AddUser();
        var ub = db.AddUserBook(seller);
        var mine = db.AddUserBook(other);
        var ids = await AddPhoto(db, ub, seller);
        using var s = new Services(db);
        var images = new ImageRepository(s.Ctx);

        Assert.Equal(ErrorCodes.BookNotOwner, await Code<ForbiddenException>(() => AddPhoto(db, ub, other)));
        Assert.Equal(ErrorCodes.BookNotOwner, await Code<ForbiddenException>(() => images.RemoveBookPhotoAsync(ub.Id, ids[0], s.User(other))));
        // 用自己的書的網址也刪不到別人的照片
        Assert.Equal(ErrorCodes.ImageNotFound, await Code<NotFoundException>(() => images.RemoveBookPhotoAsync(mine.Id, ids[0], s.User(other))));
        Assert.Equal(1, Count(db));
    }

    [Theory]
    [InlineData(UserBookStatus.Reserved)]
    [InlineData(UserBookStatus.WaitForConfirmation)]
    [InlineData(UserBookStatus.InProgress)]
    [InlineData(UserBookStatus.Completed)]
    public async Task Photos_are_locked_while_someone_is_buying(UserBookStatus status)
    {
        using var db = new TestDb();
        var seller = db.AddUser();
        var ub = db.AddUserBook(seller, status: status);
        Assert.Equal(ErrorCodes.BookNotEditable, await Code<ConflictException>(() => AddPhoto(db, ub, seller)));
    }

    [Fact]
    public async Task Rejects_missing_oversized_and_non_image_files()
    {
        using var db = new TestDb();
        var seller = db.AddUser();
        var ub = db.AddUserBook(seller);
        var big = new byte[ImageRepository.MaxImageBytes + 1];
        Jpeg.CopyTo(big, 0);
        Assert.Equal(ErrorCodes.ImageRequired, await Code<BadRequestException>(() => AddPhoto(db, ub, seller, [])));
        Assert.Equal(ErrorCodes.ImageTooLarge, await Code<BadRequestException>(() => AddPhoto(db, ub, seller, big)));
        Assert.Equal(ErrorCodes.ImageInvalid, await Code<BadRequestException>(() => AddPhoto(db, ub, seller, "<html><script>"u8.ToArray())));
        Assert.Equal(0, Count(db));
    }

    [Fact]
    public async Task Hard_deleting_a_book_deletes_its_photos()
    {
        using var db = new TestDb();
        var seller = db.AddUser();
        var ub = db.AddUserBook(seller);
        await AddPhoto(db, ub, seller);
        using var s = new Services(db);
        await new BooksRepository(s.Ctx, s.Waitlist).DeleteBookByIdAsync(ub.Id, s.User(seller), hard: true);
        Assert.Equal(0, Count(db));
    }

    [Fact]
    public async Task Replacing_the_avatar_deletes_only_the_old_avatar()
    {
        using var db = new TestDb();
        var user = db.AddUser(withProfile: true); var other = db.AddUser();
        var photo = (await AddPhoto(db, db.AddUserBook(user), user)).Single();
        async Task<Guid> Set(AppUser u) { using var s = new Services(db); return await new ImageRepository(s.Ctx).SetAvatarAsync(s.User(u), File()); }
        var others = await Set(other);
        var first = await Set(user);
        var second = await Set(user);

        using var check = new Services(db);
        var images = new ImageRepository(check.Ctx);
        Assert.Null(await images.GetAsync(first));
        var current = await images.GetAsync(second);
        Assert.Equal(Jpeg, current!.Data);
        Assert.Equal("image/jpeg", current.ContentType);  // 類型由內容判斷，不用客戶端給的 text/html
        Assert.NotNull(await images.GetAsync(photo));
        Assert.NotNull(await images.GetAsync(others));
        Assert.Equal(second, (await new UserRepository(check.Ctx).GetPublicUserAsync(user.AccountId, null)).AvatarImageId);

        await images.RemoveAvatarAsync(check.User(user));
        await images.RemoveAvatarAsync(check.User(user));  // 冪等
        Assert.Null(check.User(user).AvatarImageId);
        Assert.Null(await images.GetAsync(second));
        Assert.NotNull(await images.GetAsync(others));
    }

    [Fact]
    public async Task Email_setting_is_kept_when_the_client_does_not_send_it()
    {
        using var db = new TestDb();
        var user = db.AddUser(withProfile: true);
        async Task<bool> Update(bool? value)
        {
            using var s = new Services(db);
            var dto = new UpdateUserDto { AccountId = user.AccountId, EmailNotifications = value };
            return (await new MeRepository(s.Ctx, s.Notifications).UpdateUserInfoAsync(s.User(user), dto))!.EmailNotificationsEnabled;
        }
        Assert.True(await Update(null));
        Assert.False(await Update(false));
        Assert.False(await Update(null));
        Assert.True(await Update(true));
    }

    [Theory]
    [InlineData(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0 }, "image/png")]
    [InlineData(new byte[] { 0x52, 0x49, 0x46, 0x46, 1, 2, 3, 4, 0x57, 0x45, 0x42, 0x50 }, "image/webp")]
    [InlineData(new byte[] { 0x52, 0x49, 0x46, 0x46, 1, 2, 3, 4, 0x57, 0x41, 0x56, 0x45 }, null)]  // WAV
    [InlineData(new byte[] { 0xFF, 0xD8 }, null)]
    [InlineData(new byte[0], null)]
    public void Detects_the_format_from_the_content(byte[] data, string? expected) => Assert.Equal(expected, ImageFormat.Detect(data));
}
