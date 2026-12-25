using backend.Data;
using backend.Domain.StateMachines;
using backend.Exceptions;
using backend.Interface;
using backend.Model;
using backend.Util;
using Microsoft.EntityFrameworkCore;

namespace backend.Repository
{
    /// <summary>
    /// 書況照片與頭像。圖片存在資料庫：主機（Render 免費方案）的磁碟重啟就會清空。
    /// 前端上傳前會先縮圖，伺服器只接受小檔，資料庫容量才夠用。
    /// </summary>
    public class ImageRepository(ApplicationDBContext context) : IImageRepository
    {
        public const int MaxPhotosPerBook = 3;
        public const int MaxImageBytes = 500 * 1024;

        public Task<ImageContent?> GetAsync(Guid id) =>
            context.Images.AsNoTracking().Where(i => i.Id == id)
                .Select(i => new ImageContent(i.ContentType, i.Data))
                .FirstOrDefaultAsync();

        public async Task<List<Guid>> AddBookPhotoAsync(Guid userBookId, AppUser user, IFormFile? file)
        {
            var image = await ReadAsync(file, user);
            var book = await LoadEditableBookAsync(userBookId, user);
            var photos = await PhotosOf(userBookId).Select(i => i.SortOrder).ToListAsync();
            if (photos.Count >= MaxPhotosPerBook)
                throw new ConflictException(ErrorCodes.BookPhotoLimit, $"A book can have at most {MaxPhotosPerBook} photos.");

            image.UserBookId = userBookId;
            image.SortOrder = photos.Count == 0 ? 0 : photos[^1] + 1;
            context.Images.Add(image);
            // 一併更新書：同時上傳兩張時並發權杖會讓晚到的一方得到 409，不會超過上限
            book.UpdatedAt = DateTime.UtcNow;
            await context.SaveChangesAsync();
            return await IdsAsync(userBookId);
        }

        public async Task<List<Guid>> RemoveBookPhotoAsync(Guid userBookId, Guid photoId, AppUser user)
        {
            await LoadEditableBookAsync(userBookId, user);
            var removed = await context.Images.Where(i => i.Id == photoId && i.UserBookId == userBookId).ExecuteDeleteAsync();
            if (removed == 0) throw new NotFoundException(ErrorCodes.ImageNotFound, "Image not found.");
            return await IdsAsync(userBookId);
        }

        public async Task<Guid> SetAvatarAsync(AppUser user, IFormFile? file)
        {
            var image = await ReadAsync(file, user);
            await context.RunInTransactionAsync(async () =>
            {
                context.Images.Add(image);
                user.AvatarImageId = image.Id;
                await context.SaveChangesAsync();
                await DeleteAvatarsAsync(user.Id, except: image.Id);
            });
            return image.Id;
        }

        public Task RemoveAvatarAsync(AppUser user) =>
            context.RunInTransactionAsync(async () =>
            {
                user.AvatarImageId = null;
                await context.SaveChangesAsync();
                await DeleteAvatarsAsync(user.Id, except: null);
            });

        private Task<int> DeleteAvatarsAsync(Guid userId, Guid? except) =>
            context.Images.Where(i => i.OwnerId == userId && i.UserBookId == null && i.Id != except).ExecuteDeleteAsync();

        private IQueryable<Image> PhotosOf(Guid userBookId) =>
            context.Images.AsNoTracking().Where(i => i.UserBookId == userBookId).OrderBy(i => i.SortOrder).ThenBy(i => i.Id);

        private Task<List<Guid>> IdsAsync(Guid userBookId) => PhotosOf(userBookId).Select(i => i.Id).ToListAsync();

        private async Task<UserBook> LoadEditableBookAsync(Guid userBookId, AppUser user)
        {
            var book = await context.UserBooks.Include(b => b.AppUser).FirstOrDefaultAsync(b => b.Id == userBookId)
                ?? throw new NotFoundException(ErrorCodes.BookNotFound, "Book not found.");
            if (book.AppUser?.Id != user.Id)
                throw new ForbiddenException(ErrorCodes.BookNotOwner, "You do not own this book listing.");
            // 有人預約或交易中時不能換照片，買家看到的書況才不會變
            if (!UserBookStateMachine.SellerControlledStatuses.Contains(book.UserBookStatus))
                throw new ConflictException(ErrorCodes.BookNotEditable, "This book is part of an ongoing or completed transaction and can not be edited.");
            return book;
        }

        private static async Task<Image> ReadAsync(IFormFile? file, AppUser owner)
        {
            if (file == null || file.Length == 0) throw new BadRequestException(ErrorCodes.ImageRequired, "Image is required.");
            if (file.Length > MaxImageBytes)
                throw new BadRequestException(ErrorCodes.ImageTooLarge, $"Image is too large (max {MaxImageBytes / 1024} KB).");

            using var buffer = new MemoryStream((int)file.Length);
            await file.CopyToAsync(buffer);
            var data = buffer.ToArray();
            // 只看內容判斷格式，不相信客戶端給的檔名與類型（避免把 HTML / SVG 當圖片提供出去）
            var contentType = ImageFormat.Detect(data)
                ?? throw new BadRequestException(ErrorCodes.ImageInvalid, "Only JPEG, PNG and WebP images are supported.");
            return new Image { OwnerId = owner.Id, ContentType = contentType, Data = data };
        }
    }
}
