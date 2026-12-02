using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using backend.Dto.ReadingPost;
using backend.Model;

namespace backend.Interface
{
    public interface IReadingPostRepository
    {
        Task<List<ReadingPostDto>?> GetAllByAccountIdAsync(string accountId);
        Task<ReadingPost?> CreatePostAsync(CreateReadingPostDto postDto, AppUser appUser);
        Task<ReadingPost?> GetPostByIdAsync(Guid id);
        Task<ReadingPost?> DeletePostByIdAsync(Guid id, AppUser appUser);
        Task<ReadingPost?> UpdatePostByIdAsync(Guid id, CreateReadingPostDto dto, AppUser appUser);
        Task<ReadingPost?> LikePostByIdAsync(Guid id, LikePostDto likePostDto);
        Task<List<ReadingPostDto>?> GetAllAsync();
        Task<List<ReadingPostDto>?> SearchByKeyWordsAsync(string keyword);
    }
}