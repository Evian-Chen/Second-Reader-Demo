using backend.Dto.Book;
using backend.Model;

namespace backend.Interface
{
    public interface IAppUserService
    {
        /// <summary>
        /// 取得 Clerk 使用者對應的本地使用者；第一次出現時建立（隨機 AccountId、歡迎通知）。
        /// 已存在且 Clerk 提供了不同的 email 時，同步更新 email。
        /// </summary>
        Task<AppUser> EnsureLocalUserAsync(string clerkUserId, string? email);
        Task<UploadUserBooksResultDto> CreateUserBookAsync(List<UploadUserBooksDto> uploadDtos, AppUser appUser);
    }
}
