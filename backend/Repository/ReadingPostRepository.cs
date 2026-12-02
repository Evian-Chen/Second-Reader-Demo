using backend.Exceptions;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using backend.Data;
using backend.Dto.ReadingPost;
using backend.Interface;
using backend.Mapper;
using backend.Model;
using Microsoft.EntityFrameworkCore;

namespace backend.Repository
{
    public class ReadingPostRepository : IReadingPostRepository
    {
        private readonly ApplicationDBContext _context;
        public ReadingPostRepository(ApplicationDBContext context)
        {
            _context = context;
        }

        public async Task<ReadingPost?> CreatePostAsync(CreateReadingPostDto postDto, AppUser appUser)
        {
            var model = postDto.ToReadingPostFromCreate();
            model.AppUser = appUser;
            model.AuthorId = appUser.Id;
            await _context.ReadingPosts.AddAsync(model);
            await _context.SaveChangesAsync();
            return model;
        }

        public async Task<ReadingPost?> DeletePostByIdAsync(Guid id, AppUser appUser)
        {
            var model = await _context.ReadingPosts.Include(p => p.AppUser).FirstOrDefaultAsync(p => p.Id == id);
            if (model == null) return null;
            if (model.AuthorId != appUser.Id)
                throw new ForbiddenException(ErrorCodes.PostNotOwner, "You are not the author of this post.");
            _context.ReadingPosts.Remove(model);
            await _context.SaveChangesAsync();
            return model;
        }

        public async Task<List<ReadingPostDto>?> GetAllAsync()
        {
            var posts = await _context.ReadingPosts.Include(p => p.AppUser).OrderByDescending(p => p.CreatedAt).ToListAsync();
            return [.. posts.Select(p => p.ToReadingPostDto())];
        }

        public async Task<List<ReadingPostDto>?> GetAllByAccountIdAsync(string accountId)
        {
            var posts = await _context.ReadingPosts.Include(p => p.AppUser).Where(p => p.AppUser!.AccountId == accountId).OrderByDescending(p => p.CreatedAt).ToListAsync();
            return posts.Select(p => p.ToReadingPostDto()).ToList();
        }

        public async Task<ReadingPost?> GetPostByIdAsync(Guid id)
        {
            var post = await _context.ReadingPosts.Include(p => p.AppUser).FirstOrDefaultAsync(p => p.Id == id);
            return post;
        }

        public async Task<ReadingPost?> LikePostByIdAsync(Guid id, LikePostDto likePostDto)
        {
            var model = await _context.ReadingPosts.Include(p => p.AppUser).FirstOrDefaultAsync(p => p.Id == id);
            if (model == null) return null;
            model.Likes = Math.Max(0, model.Likes + likePostDto.likeCount);
            await _context.SaveChangesAsync();
            return model;
        }

        public async Task<List<ReadingPostDto>?> SearchByKeyWordsAsync(string keyword)
        {
            if (string.IsNullOrWhiteSpace(keyword)) return [];
            var model = await _context.ReadingPosts.Include(p => p.AppUser)
                .Where(p => p.Content.Contains(keyword) || p.Title.Contains(keyword))
                .OrderByDescending(p => p.CreatedAt)
                .ToListAsync();
            return [.. model.Select(m => m.ToReadingPostDto())];
        }

        public async Task<ReadingPost?> UpdatePostByIdAsync(Guid id, CreateReadingPostDto dto, AppUser appUser)
        {
            var model = await _context.ReadingPosts.Include(p => p.AppUser).FirstOrDefaultAsync(p => p.Id == id);
            if (model == null) return null;
            if (model.AuthorId != appUser.Id)
                throw new ForbiddenException(ErrorCodes.PostNotOwner, "You are not the author of this post.");
            model.Title = dto.Title;
            model.Content = dto.Content;
            model.Rating = dto.Rating;
            model.UpdatedAt = DateTime.UtcNow;  // 時間由伺服器決定，不信任客戶端
            await _context.SaveChangesAsync();
            return model;
        }
    }
}