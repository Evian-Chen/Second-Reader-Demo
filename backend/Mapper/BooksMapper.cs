using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using backend.Data;
using backend.Dto.Book;
using backend.Dto.UserBook;
using backend.Enums;
using backend.Model;

namespace backend.Mapper
{
    public static class BooksMapper
    {
        /// <summary>
        /// 投影成書籍頁的 DTO：排隊人數與登入者的狀態以子查詢計算，一次查詢就取得全部。
        /// 未登入傳 <see cref="Guid.Empty"/>，它不會對應任何使用者。
        /// </summary>
        public static IQueryable<UserBookListingDetailDto> ToDetailQuery(this IQueryable<UserBook> query, ApplicationDBContext context, Guid viewerId) =>
            query.Select(ub => new UserBookListingDetailDto
            {
                UserBookId = ub.Id,
                BookCondition = ub.BookCondition,
                SellerPayMethods = ub.SellerPayMethods.Select(pm => pm.PayMethod).ToList(),
                SellerDeliveryMethods = ub.SellerDeliveryMethods.Select(dm => dm.DeliveryMethod).ToList(),
                Price = ub.Price,
                UserBookStatus = ub.UserBookStatus,
                CreatedAt = ub.CreatedAt,
                SellerAccountId = ub.AppUser!.AccountId,
                SellerAvatarImageId = ub.AppUser.AvatarImageId,
                PhotoIds = ub.Photos.OrderBy(p => p.SortOrder).ThenBy(p => p.Id).Select(p => p.Id).ToList(),
                WaitingCount = context.Waitlists.Count(w => w.UserBookId == ub.Id && w.WaitlistStatus == WaitlistStatus.Waiting),
                SavedByMe = context.SavedBooks.Any(s => s.UserBookId == ub.Id && s.UserId == viewerId),
                InMyCart = context.CartItems.Any(ci => ci.UserBookId == ub.Id && ci.Cart!.UserId == viewerId),
                InMyQueue = context.Waitlists.Any(w => w.UserBookId == ub.Id && w.WaiterId == viewerId && w.WaitlistStatus == WaitlistStatus.Waiting),
                Book = new UserBookSummaryDto
                {
                    UserBookId = ub.Id,
                    Title = ub.Book!.Title,
                    ISBN = ub.Book.ISBN,
                    Author = ub.Book.Author,
                    Description = ub.Book.Description,
                    BookCategory = ub.Book.BookCategory,
                    UserBookStatus = ub.UserBookStatus,
                    SellerAccountId = ub.AppUser.AccountId,
                    Price = ub.Price,
                    CoverImageId = ub.Photos.OrderBy(p => p.SortOrder).ThenBy(p => p.Id).Select(p => (Guid?)p.Id).FirstOrDefault()
                }
            });

        public static UserBookSummaryDto ToUserBookSummaryDto(this UserBook userBook)
        {
            if (userBook.Book == null) throw new InvalidOperationException("userBook.Book must be loaded (missing Include(Book)).");
            return new UserBookSummaryDto
            {
                UserBookId = userBook.Id,
                Title = userBook.Book.Title,
                ISBN = userBook.Book.ISBN,
                Author = userBook.Book.Author,
                Description = userBook.Book.Description,
                BookCategory = userBook.Book.BookCategory,
                UserBookStatus = userBook.UserBookStatus,
                SellerAccountId = userBook.AppUser!.AccountId,
                Price = userBook.Price
            };
        }

        /// <summary>列表查詢用的投影（只取需要的欄位，不需要 Include）</summary>
        public static readonly System.Linq.Expressions.Expression<Func<UserBook, UserBookSummaryDto>> SummaryProjection = ub => new UserBookSummaryDto
        {
            UserBookId = ub.Id,
            Title = ub.Book!.Title,
            ISBN = ub.Book.ISBN,
            Author = ub.Book.Author,
            Description = ub.Book.Description,
            BookCategory = ub.Book.BookCategory,
            UserBookStatus = ub.UserBookStatus,
            SellerAccountId = ub.AppUser!.AccountId,
            Price = ub.Price,
            CoverImageId = ub.Photos.OrderBy(p => p.SortOrder).ThenBy(p => p.Id).Select(p => (Guid?)p.Id).FirstOrDefault()
        };

        public static UserBook ToUserBookModelFromUpload(this UploadUserBooksDto uploadDto)
        {
            return new UserBook
            {
                BookCondition = uploadDto.BookCondition,
                SellerPayMethods = uploadDto.SellerPayMethods
                    .Select(pm => new UserBookPayMethod { PayMethod = pm })
                    .ToList(),
                SellerDeliveryMethods = uploadDto.SellerDeliveryMethods
                    .Select(dm => new UserBookDeliveryMethod { DeliveryMethod = dm })
                    .ToList(),
                Price = uploadDto.Price,
                UserBookStatus = uploadDto.UserBookStatus,
                CreatedAt = DateTime.UtcNow,  // 不信任客戶端時間
            };
        }

        public static Book ToBookModelDto(this UserBookSummaryDto bookSummaryDto)
        {
            return new Book
            {
                Title = bookSummaryDto.Title,
                ISBN = bookSummaryDto.ISBN,
                Author = bookSummaryDto.Author,
                Description = bookSummaryDto.Description,
                BookCategory = bookSummaryDto.BookCategory,
            };
        }
    }
}