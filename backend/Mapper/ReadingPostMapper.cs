using System;
using backend.Dto.ReadingPost;
using backend.Model;

namespace backend.Mapper
{
    public static class ReadingPostMapper
    {
        /// <summary>需已載入 AppUser；Book 有載入才會帶出。LikedByMe 由呼叫端決定。</summary>
        public static ReadingPostDto ToReadingPostDto(this ReadingPost model, bool likedByMe = false)
        {
            return new ReadingPostDto
            {
                Id = model.Id,
                Title = model.Title,
                Content = model.Content,
                Rating = model.Rating,
                Likes = model.Likes,
                CommentCount = model.CommentCount,
                CreatedAt = model.CreatedAt,
                UpdatedAt = model.UpdatedAt,
                AccountId = model.AppUser!.AccountId,
                AvatarImageId = model.AppUser.AvatarImageId,
                LikedByMe = likedByMe,
                BookId = model.BookId,
                Book = model.Book == null ? null : new PostBookDto
                {
                    Id = model.Book.Id,
                    Title = model.Book.Title,
                    Author = model.Book.Author,
                    ISBN = model.Book.ISBN
                }
            };
        }

        public static ReadingPost ToReadingPostFromCreate(this CreateReadingPostDto dto)
        {
            var now = DateTime.UtcNow;
            return new ReadingPost
            {
                Title = dto.Title.Trim(),
                Content = dto.Content.Trim(),
                Rating = dto.Rating,
                BookId = dto.BookId,
                CommentCount = 0,
                CreatedAt = now,
                UpdatedAt = now,
            };
        }
    }
}
