using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using backend.Dto.Book;
using backend.Dto.UserBook;
using backend.Enums;
using backend.Model;

namespace backend.Mapper
{
    public static class BooksMapper
    {
        public static UserBookListingDetailDto ToUserBookListingDetailDto(this UserBook userBook)
        {
            if (userBook.Book == null) throw new InvalidOperationException("userBook.Book must be loaded (missing Include(Book)).");
            return new UserBookListingDetailDto
            {
                UserBookId = userBook.Id,
                BookCondition = userBook.BookCondition,
                SellerPayMethods = userBook.SellerPayMethods.Select(pm => pm.PayMethod).ToList(),
                SellerDeliveryMethods = userBook.SellerDeliveryMethods.Select(pm => pm.DeliveryMethod).ToList(),
                Price = userBook.Price,
                UserBookStatus = userBook.UserBookStatus,
                CreatedAt = userBook.CreatedAt,
                SellerAccountId = userBook.AppUser?.AccountId ?? null,
                Book = new UserBookSummaryDto
                {
                    UserBookId = userBook.Id,
                    ISBN = userBook.Book.ISBN,
                    Title = userBook.Book.Title,
                    Author = userBook.Book.Author,
                    Description = userBook.Book.Description,
                    BookCategory = userBook.Book.BookCategory,
                    UserBookStatus = userBook.UserBookStatus,
                    SellerAccountId = userBook.AppUser!.AccountId,
                    Price = userBook.Price
                }
            };
        }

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
            Price = ub.Price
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