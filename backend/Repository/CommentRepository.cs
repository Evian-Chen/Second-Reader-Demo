using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using backend.Data;
using backend.Dto.Comment;
using backend.Exceptions;
using backend.Interface;
using backend.Mapper;
using backend.Model;
using Microsoft.EntityFrameworkCore;

namespace backend.Repository
{
    public class CommentRepository : ICommentRepository
    {
        private readonly ApplicationDBContext _context;
        private readonly IMeNotificationRepository _notiRepo;
        public CommentRepository(ApplicationDBContext context, IMeNotificationRepository notiRepo)
        {
            _context = context;
            _notiRepo = notiRepo;
        }

        public async Task<CommentDto> CreateCommentAsync(CreateCommentDto createCommentDto, AppUser user)
        {
            var post = await _context.ReadingPosts.AsNoTracking().FirstOrDefaultAsync(r => r.Id == createCommentDto.PostId)
                            ?? throw new NotFoundException(ErrorCodes.PostNotFound, "No such post.");

            var commentId = Guid.NewGuid();
            var rootId = commentId;
            var depth = 0;
            Comment? rootComment = null;

            if (createCommentDto.ParentId != null)  // 非第一筆留言
            {
                var parentComment = await _context.Comments.AsNoTracking().FirstOrDefaultAsync(c => c.Id == createCommentDto.ParentId)
                                        ?? throw new NotFoundException(ErrorCodes.CommentNotFound, "No such parent comment.");
                if (parentComment.PostId != createCommentDto.PostId)
                    throw new BadRequestException(ErrorCodes.ValidationError, "Parent comment does not belong to this post.");
                rootId = parentComment.RootId;
                depth = parentComment.Depth + 1;

                rootComment = await _context.Comments.AsNoTracking().FirstOrDefaultAsync(c => c.Id == rootId)
                                  ?? throw new NotFoundException(ErrorCodes.CommentNotFound, "No such root comment.");
            }

            var newComment = new Comment
            {
                Id = commentId,
                Content = createCommentDto.Content.Trim(),
                IsDeleted = false,
                CreatedAt = DateTime.UtcNow,  // 時間由伺服器決定

                PostId = createCommentDto.PostId,
                ParentId = createCommentDto.ParentId,
                RootId = rootId,
                Depth = depth,
                ChildCommentCount = 0,

                AuthorId = user.Id,
            };

            // 留言、計數與通知放同一個交易；計數用資料庫端原子更新，避免同時留言互相覆蓋
            await _context.RunInTransactionAsync(async () =>
            {
                _context.Comments.Add(newComment);
                await _context.SaveChangesAsync();

                await _context.ReadingPosts.Where(p => p.Id == post.Id)
                    .ExecuteUpdateAsync(s => s.SetProperty(p => p.CommentCount, p => p.CommentCount + 1));
                if (rootComment != null)
                    await _context.Comments.Where(c => c.Id == rootComment.Id)
                        .ExecuteUpdateAsync(s => s.SetProperty(c => c.ChildCommentCount, c => c.ChildCommentCount + 1));

                if (rootComment != null && rootComment.AuthorId != user.Id)
                    await _notiRepo.InformCommentCreaterNewCommentAsync(user, rootComment.Id, newComment.Id);
                if (post.AuthorId != user.Id)
                    await _notiRepo.InformPostCreaterNewCommentAsync(user, post.Id, newComment.Id);
                await _context.SaveChangesAsync();  // 通知方法只 Add、不存檔，這裡一併儲存
            });

            return newComment.FromCommentModelToCommentDto(user.AccountId);
        }

        public async Task<CommentDto> UpdateCommentAsync(Guid commentId, UpdateCommentDto updateCommentDto, AppUser user)
        {
            var existing = await _context.Comments.FirstOrDefaultAsync(c => c.Id == commentId)
                                ?? throw new NotFoundException(ErrorCodes.CommentNotFound, "No such comment.");
            if (existing.AuthorId != user.Id)
                throw new ForbiddenException(ErrorCodes.CommentNotOwner, "This user does not own this comment.");
            if (existing.IsDeleted)  // 已刪除的留言不能再編輯
                throw new NotFoundException(ErrorCodes.CommentNotFound, "No such comment.");

            existing.Content = updateCommentDto.Content.Trim();
            await _context.SaveChangesAsync();
            return existing.FromCommentModelToCommentDto(user.AccountId);
        }

        public async Task DeleteCommentAsync(Guid commentId, AppUser user)
        {
            var existing = await _context.Comments.AsNoTracking().FirstOrDefaultAsync(c => c.Id == commentId)
                                ?? throw new NotFoundException(ErrorCodes.CommentNotFound, "No such comment.");
            if (existing.AuthorId != user.Id)
                throw new ForbiddenException(ErrorCodes.CommentNotOwner, "This user does not own this comment.");

            await _context.RunInTransactionAsync(async () =>
            {
                // 條件式軟刪除：只有第一次刪除才會調整計數（重複刪除是冪等的）
                var changed = await _context.Comments.Where(c => c.Id == commentId && !c.IsDeleted)
                    .ExecuteUpdateAsync(s => s.SetProperty(c => c.IsDeleted, true));
                if (changed == 0) return;

                await _context.ReadingPosts.Where(p => p.Id == existing.PostId && p.CommentCount > 0)
                    .ExecuteUpdateAsync(s => s.SetProperty(p => p.CommentCount, p => p.CommentCount - 1));
                if (existing.Depth > 0)
                    await _context.Comments.Where(c => c.Id == existing.RootId && c.ChildCommentCount > 0)
                        .ExecuteUpdateAsync(s => s.SetProperty(c => c.ChildCommentCount, c => c.ChildCommentCount - 1));
            });
        }

        public async Task<List<CommentDto>> GetChildCommentsByRootIdAsync(Guid rootId)
        {
            // 回覆列表不含主留言本身（主留言的 RootId == Id）
            var comments = await _context.Comments.AsNoTracking().Include(c => c.Author)
                                .Where(c => c.RootId == rootId && c.Id != rootId)
                                .OrderBy(c => c.CreatedAt).ThenBy(c => c.Id)
                                .ToListAsync();
            return [.. comments.Select(c => c.FromCommentModelToCommentDto())];
        }

        public async Task<List<CommentDto>> GetRootCommentsByPostIdAsync(Guid postId, int pageNum, int pageSize)
        {
            pageNum = Math.Max(1, pageNum);
            pageSize = Math.Clamp(pageSize, 1, 100);
            var comments = await _context.Comments.AsNoTracking().Include(c => c.Author)
                                .Where(c => c.PostId == postId && c.Id == c.RootId)
                                .OrderBy(c => c.CreatedAt).ThenBy(c => c.Id)
                                .Skip((pageNum - 1) * pageSize).Take(pageSize)
                                .ToListAsync();
            return [.. comments.Select(c => c.FromCommentModelToCommentDto())];
        }
    }
}
