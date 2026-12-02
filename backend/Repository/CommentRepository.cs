using backend.Exceptions;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using backend.Data;
using backend.Dto.Comment;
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
            var commentId = Guid.NewGuid();
            Guid rootId = commentId;
            var depth = 0;
            var childCommentCount = 0;
            // 先假設只有 root comment 需要 child comment count

            var post = await _context.ReadingPosts.Include(r => r.AppUser).FirstOrDefaultAsync(r => r.Id == createCommentDto.PostId)
                            ?? throw new NotFoundException(ErrorCodes.PostNotFound, "No such post.");

            if (createCommentDto.ParentId != null)  // 非第一筆留言
            {
                var parentComment = await _context.Comments.FirstOrDefaultAsync(c => c.Id == createCommentDto.ParentId)
                                        ?? throw new NotFoundException(ErrorCodes.CommentNotFound, "No such parent comment.");
                if (parentComment.PostId != createCommentDto.PostId)
                    throw new BadRequestException(ErrorCodes.ValidationError, "Parent comment does not belong to this post.");
                rootId = parentComment.RootId;
                depth = parentComment.Depth + 1;

                var rootComment = await _context.Comments.FirstOrDefaultAsync(c => c.Id == rootId)
                                        ?? throw new NotFoundException(ErrorCodes.CommentNotFound, "No such root comment.");
                rootComment.ChildCommentCount++;

                if (rootComment.AuthorId != user.Id)
                {
                    await _notiRepo.InformCommentCreaterNewCommentAsync(user, rootComment.Id);
                }
            }

            var newComment = new Comment
            {
                Id = commentId,
                Content = createCommentDto.Content,
                IsDeleted = false,
                CreatedAt = DateTime.UtcNow,

                PostId = createCommentDto.PostId,
                ParentId = createCommentDto.ParentId,
                RootId = rootId,
                Depth = depth,
                ChildCommentCount = childCommentCount,

                AuthorId = user.Id,
                AuthorAccountId = user.AccountId,
                Author = user
            };

            if (user.Id != post.AppUser!.Id)
            {
                await _notiRepo.InformPostCreaterNewCommentAsync(user, post.Id);
            }

            var result = await _context.Comments.AddAsync(newComment);
            post.CommentCount++;
            await _context.SaveChangesAsync();
            return result.Entity.FromCommentModelToCommentDto();
        }

        public async Task DeleteCommentAsync(Guid commentId, AppUser user)
        {
            var existing = await _context.Comments.FirstOrDefaultAsync(c => c.Id == commentId)
                                ?? throw new NotFoundException(ErrorCodes.CommentNotFound, "No such comment.");
            if (existing.AuthorId != user.Id)
                throw new ForbiddenException(ErrorCodes.CommentNotOwner, "This user does not own this comment.");
            existing.IsDeleted = true;
            await _context.SaveChangesAsync();
            return;
        }

        public async Task<List<CommentDto>> GetChildCommentsByRootIdAsync(Guid rootId)
        {
            // 回覆列表不含主留言本身（主留言的 RootId == Id）
            var comments = await _context.Comments
                                .Where(c => c.RootId == rootId && c.Id != rootId)
                                .OrderBy(c => c.CreatedAt)
                                .ToListAsync();
            return [.. comments.Select(c => c.FromCommentModelToCommentDto())];
        }

        public async Task<List<CommentDto>> GetRootCommentsByPostIdAsync(Guid postId)
        {
            var comments = await _context.Comments
                                .Where(c => c.PostId == postId && c.Id == c.RootId)
                                .OrderBy(c => c.CreatedAt)
                                .ToListAsync();
            return [.. comments.Select(c => c.FromCommentModelToCommentDto())];
        }
    }
}
