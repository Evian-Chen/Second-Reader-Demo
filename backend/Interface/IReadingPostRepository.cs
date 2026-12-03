using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using backend.Dto.ReadingPost;
using backend.Model;

namespace backend.Interface
{
    public interface IReadingPostRepository
    {
        /// <param name="viewer">目前登入者（可為 null），用來計算 LikedByMe</param>
        Task<List<ReadingPostDto>> GetAllAsync(int pageNum, int pageSize, AppUser? viewer);
        Task<List<ReadingPostDto>> GetAllByAccountIdAsync(string accountId, int pageNum, int pageSize, AppUser? viewer);
        Task<List<ReadingPostDto>> SearchByKeyWordsAsync(string keyword, int pageNum, int pageSize, AppUser? viewer);
        Task<List<ReadingPostDto>> GetByBookIdAsync(Guid bookId, int pageNum, int pageSize, AppUser? viewer);
        Task<ReadingPostDto?> GetPostByIdAsync(Guid id, AppUser? viewer);
        Task<ReadingPostDto> CreatePostAsync(CreateReadingPostDto postDto, AppUser appUser);
        Task<ReadingPostDto?> UpdatePostByIdAsync(Guid id, CreateReadingPostDto dto, AppUser appUser);
        Task<bool> DeletePostByIdAsync(Guid id, AppUser appUser);
        /// <summary>冪等：已按過讚則不變。回傳最新貼文；貼文不存在回傳 null。</summary>
        Task<ReadingPostDto?> LikePostAsync(Guid id, AppUser user);
        /// <summary>冪等：沒按過讚則不變。</summary>
        Task<ReadingPostDto?> UnlikePostAsync(Guid id, AppUser user);
    }
}
