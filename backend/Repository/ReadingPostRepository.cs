using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using backend.Data;
using backend.Dto.ReadingPost;
using backend.Exceptions;
using backend.Interface;
using backend.Mapper;
using backend.Model;
using Microsoft.EntityFrameworkCore;

namespace backend.Repository
{
    public class ReadingPostRepository : IReadingPostRepository
    {
        private readonly ApplicationDBContext _context;
        private readonly IMeNotificationRepository _notiRepo;
        public ReadingPostRepository(ApplicationDBContext context, IMeNotificationRepository notiRepo)
        {
            _context = context;
            _notiRepo = notiRepo;
        }

        /// <summary>投影成 DTO（只取需要的欄位，LikedByMe 以子查詢計算，避免 N+1）</summary>
        private IQueryable<ReadingPostDto> Project(IQueryable<ReadingPost> query, AppUser? viewer)
        {
            var viewerId = viewer?.Id ?? Guid.Empty;  // Guid.Empty 不會對應任何使用者 → 未登入一律 false
            return query.Select(p => new ReadingPostDto
            {
                Id = p.Id,
                Title = p.Title,
                Content = p.Content,
                Rating = p.Rating,
                Likes = p.Likes,
                CommentCount = p.CommentCount,
                CreatedAt = p.CreatedAt,
                UpdatedAt = p.UpdatedAt,
                AccountId = p.AppUser!.AccountId,
                LikedByMe = _context.PostLikes.Any(l => l.PostId == p.Id && l.UserId == viewerId),
                BookId = p.BookId,
                Book = p.Book == null ? null : new PostBookDto
                {
                    Id = p.Book.Id,
                    Title = p.Book.Title,
                    Author = p.Book.Author,
                    ISBN = p.Book.ISBN
                }
            });
        }

        private async Task<List<ReadingPostDto>> PageAsync(IQueryable<ReadingPost> query, int pageNum, int pageSize, AppUser? viewer)
        {
            pageNum = Math.Max(1, pageNum);
            pageSize = Math.Clamp(pageSize, 1, 100);
            // CreatedAt 相同時以 Id 當第二排序，翻頁才穩定
            var ordered = query.OrderByDescending(p => p.CreatedAt).ThenBy(p => p.Id)
                .Skip((pageNum - 1) * pageSize).Take(pageSize);
            return await Project(ordered, viewer).AsNoTracking().ToListAsync();
        }

        public Task<List<ReadingPostDto>> GetAllAsync(int pageNum, int pageSize, AppUser? viewer)
            => PageAsync(_context.ReadingPosts, pageNum, pageSize, viewer);

        public Task<List<ReadingPostDto>> GetAllByAccountIdAsync(string accountId, int pageNum, int pageSize, AppUser? viewer)
            => PageAsync(_context.ReadingPosts.Where(p => p.AppUser!.AccountId == accountId), pageNum, pageSize, viewer);

        public Task<List<ReadingPostDto>> GetByBookIdAsync(Guid bookId, int pageNum, int pageSize, AppUser? viewer)
            => PageAsync(_context.ReadingPosts.Where(p => p.BookId == bookId), pageNum, pageSize, viewer);

        public Task<List<ReadingPostDto>> SearchByKeyWordsAsync(string keyword, int pageNum, int pageSize, AppUser? viewer)
        {
            keyword = keyword?.Trim() ?? string.Empty;
            if (keyword.Length == 0) return Task.FromResult(new List<ReadingPostDto>());

            // 不分大小寫，且把使用者輸入的 % _ \ 當成一般字元
            var pattern = "%" + keyword.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
            var query = _context.ReadingPosts.Where(p =>
                EF.Functions.ILike(p.Title, pattern, "\\") ||
                EF.Functions.ILike(p.Content, pattern, "\\") ||
                (p.Book != null && EF.Functions.ILike(p.Book.Title, pattern, "\\")));
            return PageAsync(query, pageNum, pageSize, viewer);
        }

        public async Task<ReadingPostDto?> GetPostByIdAsync(Guid id, AppUser? viewer)
        {
            return await Project(_context.ReadingPosts.Where(p => p.Id == id), viewer)
                .AsNoTracking().FirstOrDefaultAsync();
        }

        private async Task EnsureBookExistsAsync(Guid? bookId)
        {
            if (bookId == null) return;
            if (!await _context.Books.AnyAsync(b => b.Id == bookId))
                throw new NotFoundException(ErrorCodes.BookNotFound, "Book not found.");
        }

        public async Task<ReadingPostDto> CreatePostAsync(CreateReadingPostDto postDto, AppUser appUser)
        {
            await EnsureBookExistsAsync(postDto.BookId);
            var model = postDto.ToReadingPostFromCreate();
            model.AuthorId = appUser.Id;
            await _context.ReadingPosts.AddAsync(model);
            await _context.SaveChangesAsync();
            return (await GetPostByIdAsync(model.Id, appUser))!;
        }

        public async Task<ReadingPostDto?> UpdatePostByIdAsync(Guid id, CreateReadingPostDto dto, AppUser appUser)
        {
            var model = await _context.ReadingPosts.FirstOrDefaultAsync(p => p.Id == id);
            if (model == null) return null;
            if (model.AuthorId != appUser.Id)
                throw new ForbiddenException(ErrorCodes.PostNotOwner, "You are not the author of this post.");
            await EnsureBookExistsAsync(dto.BookId);

            model.Title = dto.Title.Trim();
            model.Content = dto.Content.Trim();
            model.Rating = dto.Rating;
            model.BookId = dto.BookId;                  // 全覆蓋：沒帶 BookId 代表移除關聯
            model.UpdatedAt = DateTime.UtcNow;          // 時間由伺服器決定，不信任客戶端
            await _context.SaveChangesAsync();
            return await GetPostByIdAsync(id, appUser);
        }

        public async Task<bool> DeletePostByIdAsync(Guid id, AppUser appUser)
        {
            var model = await _context.ReadingPosts.FirstOrDefaultAsync(p => p.Id == id);
            if (model == null) return false;
            if (model.AuthorId != appUser.Id)
                throw new ForbiddenException(ErrorCodes.PostNotOwner, "You are not the author of this post.");
            _context.ReadingPosts.Remove(model);        // 讚、留言、收藏皆為 cascade
            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<ReadingPostDto?> LikePostAsync(Guid id, AppUser user)
        {
            if (!await _context.ReadingPosts.AnyAsync(p => p.Id == id)) return null;

            await _context.RunInTransactionAsync(async () =>
            {
                // 複合主鍵 (UserId, PostId) 是冪等的保證：已存在 → 0 列 → 不加總數
                var inserted = await _context.Database.ExecuteSqlInterpolatedAsync(
                    $@"INSERT INTO ""PostLike"" (""UserId"", ""PostId"", ""CreatedAt"") VALUES ({user.Id}, {id}, {DateTime.UtcNow}) ON CONFLICT DO NOTHING");
                if (inserted > 0)
                {
                    await _context.ReadingPosts.Where(p => p.Id == id)
                        .ExecuteUpdateAsync(s => s.SetProperty(p => p.Likes, p => p.Likes + 1));
                    // 真的新增了讚才通知作者（重複按讚、自己按自己都不會）
                    if (await _notiRepo.NotifyPostLikedAsync(user, id) != null)
                        await _context.SaveChangesAsync();
                }
            });
            return await GetPostByIdAsync(id, user);
        }

        public async Task<ReadingPostDto?> UnlikePostAsync(Guid id, AppUser user)
        {
            if (!await _context.ReadingPosts.AnyAsync(p => p.Id == id)) return null;

            await _context.RunInTransactionAsync(async () =>
            {
                var removed = await _context.PostLikes.Where(l => l.PostId == id && l.UserId == user.Id).ExecuteDeleteAsync();
                if (removed > 0)
                    await _context.ReadingPosts.Where(p => p.Id == id && p.Likes > 0)
                        .ExecuteUpdateAsync(s => s.SetProperty(p => p.Likes, p => p.Likes - 1));
            });
            return await GetPostByIdAsync(id, user);
        }
    }
}
