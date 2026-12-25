using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using backend.Dto.Comment;
using backend.Model;

namespace backend.Mapper
{
    public static class CommentMapper
    {
        public static CommentDto FromCommentModelToCommentDto(this Comment model, AppUser? author = null)
        {
            return new CommentDto
            {
                Id = model.Id,
                Content = model.IsDeleted ? string.Empty : model.Content,  // 軟刪除的留言不回傳內容
                IsDeleted = model.IsDeleted,
                CreatedAt = model.CreatedAt,
                PostId = model.PostId,
                ParentId = model.ParentId,
                RootId = model.RootId,
                Depth = model.Depth,
                ChildCommentCount = model.ChildCommentCount,
                AuthorId = model.AuthorId,
                // 查詢時需 Include(Author)；剛建立 / 編輯的留言由呼叫端傳入作者
                AuthorAccountId = (author ?? model.Author)?.AccountId ?? string.Empty,
                AuthorAvatarImageId = (author ?? model.Author)?.AvatarImageId
            };
        }
    }
}