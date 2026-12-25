using backend.Data;
using backend.Dto.ReadingPost;
using backend.Enums;
using backend.Model;

namespace backend.Mapper
{
    public static class ReadingPostProjection
    {
        /// <summary>
        /// 投影成 DTO（只取需要的欄位；LikedByMe / SavedByMe / 上架數以子查詢計算，避免 N+1）。
        /// 未登入傳 <see cref="Guid.Empty"/>，它不會對應任何使用者。
        /// </summary>
        public static IQueryable<ReadingPostDto> ToDtoQuery(this IQueryable<ReadingPost> query, ApplicationDBContext context, Guid viewerId) =>
            query.Select(p => new ReadingPostDto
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
                AvatarImageId = p.AppUser.AvatarImageId,
                LikedByMe = context.PostLikes.Any(l => l.PostId == p.Id && l.UserId == viewerId),
                SavedByMe = context.SavedPosts.Any(s => s.PostId == p.Id && s.UserId == viewerId),
                BookId = p.BookId,
                Book = p.Book == null ? null : new PostBookDto
                {
                    Id = p.Book.Id,
                    Title = p.Book.Title,
                    Author = p.Book.Author,
                    ISBN = p.Book.ISBN,
                    ListedCount = context.UserBooks.Count(ub => ub.BookId == p.BookId && ub.UserBookStatus == UserBookStatus.Listed),
                }
            });
    }
}
