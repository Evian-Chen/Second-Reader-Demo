using backend.Model;

namespace backend.Interface
{
    public record ImageContent(string ContentType, byte[] Data);

    public interface IImageRepository
    {
        Task<ImageContent?> GetAsync(Guid id);
        /// <summary>替自己上架的書加一張書況照片，回傳這本書目前所有照片的 Id（依顯示順序）</summary>
        Task<List<Guid>> AddBookPhotoAsync(Guid userBookId, AppUser user, IFormFile? file);
        Task<List<Guid>> RemoveBookPhotoAsync(Guid userBookId, Guid photoId, AppUser user);
        /// <summary>設定或更換頭像，回傳新圖片的 Id</summary>
        Task<Guid> SetAvatarAsync(AppUser user, IFormFile? file);
        Task RemoveAvatarAsync(AppUser user);
    }
}
