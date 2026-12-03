using backend.Exceptions;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using backend.Data;
using backend.Domain.StateMachines;
using backend.Dto.Book;
using backend.Dto.UserBook;
using backend.Enums;
using backend.Interface;
using backend.Mapper;
using backend.Model;
using Microsoft.EntityFrameworkCore;

namespace backend.Repository
{
    public class BooksRepository : IBooksRepository
    {
        private readonly ApplicationDBContext _context;
        private readonly IWaitlistRepository _waitRepo;
        public BooksRepository(ApplicationDBContext context, IWaitlistRepository waitRepo)
        {
            _context = context;
            _waitRepo = waitRepo;
        }

        // 賣家可自行編輯 / 下架的狀態；其他狀態（已被預約、等待確認、交易中、已完成）屬於交易流程，不可直接修改。
        private static readonly UserBookStatus[] SellerEditableStatuses = UserBookStateMachine.SellerControlledStatuses;

        private static void EnsureOwner(UserBook userBook, AppUser user)
        {
            if (userBook.AppUser?.Id != user.Id)
                throw new ForbiddenException(ErrorCodes.BookNotOwner, "You do not own this book listing.");
        }

        public async Task<UserBook?> DeleteBookByIdAsync(Guid id, AppUser user, bool? hard)
        {
            // TODO(Phase 5): 賣家下架「被預約 / 交易中」的書時，需處理購物車、排隊與訂單並通知相關人。目前先禁止。
            var book = await _context.UserBooks.Include(ub => ub.Book).Include(ub => ub.AppUser).FirstOrDefaultAsync(u => u.Id == id);
            if (book == null) return null;
            EnsureOwner(book, user);

            if (!SellerEditableStatuses.Contains(book.UserBookStatus))
                throw new ConflictException(ErrorCodes.BookNotDeletable, "This book is part of an ongoing or completed transaction and can not be removed.");

            if (hard == true)
            {
                var hasOrders = await _context.OrderItems.AnyAsync(oi => oi.UserBookId == id);
                if (hasOrders)
                    throw new ConflictException(ErrorCodes.BookNotDeletable, "This book has order history and can only be delisted.");
                _context.UserBooks.Remove(book);
            }
            else
            {
                UserBookStateMachine.Instance.EnsureTransition(book.UserBookStatus, UserBookStatus.Delisted);
                book.UserBookStatus = UserBookStatus.Delisted;  // 下架書籍
                book.UpdatedAt = DateTime.UtcNow;
            }
            await _waitRepo.RemoveWaitlistAsync(id);  // 通知並移除所有等待這本書的使用者
            await _context.SaveChangesAsync();
            return book;
        }

        public async Task<UserBook?> EditUserBookById(Guid id, AppUser user, UpdateUserBookDto updateUserBookDto)
        {
            var userBook = await _context.UserBooks
                    .Include(ub => ub.SellerPayMethods)
                    .Include(ub => ub.SellerDeliveryMethods)
                    .Include(ub => ub.AppUser)
                    .Include(b => b.Book).FirstOrDefaultAsync(b => b.Id == id);
            if (userBook == null) return null;
            EnsureOwner(userBook, user);

            if (!SellerEditableStatuses.Contains(userBook.UserBookStatus))
                throw new ConflictException(ErrorCodes.BookNotEditable, "This book is part of an ongoing or completed transaction and can not be edited.");
            // 賣家只能在 草稿 / 上架 / 下架 之間切換，其餘狀態由購物車與訂單流程決定
            if (!SellerEditableStatuses.Contains(updateUserBookDto.UserBookStatus))
                throw new ConflictException(ErrorCodes.BookStatusTransitionNotAllowed, "Status can only be set to Drafted, Listed or Delisted.");

            UserBookStateMachine.Instance.EnsureTransition(userBook.UserBookStatus, updateUserBookDto.UserBookStatus);

            var wasListed = userBook.UserBookStatus == UserBookStatus.Listed;
            userBook.BookCondition = updateUserBookDto.bookCondition;
            userBook.Price = updateUserBookDto.Price;
            userBook.UserBookStatus = updateUserBookDto.UserBookStatus;
            userBook.UpdatedAt = DateTime.UtcNow;
            userBook.SellerDeliveryMethods.Clear();
            userBook.SellerPayMethods.Clear();
            foreach (var d in updateUserBookDto.SellerDeliveryMethods.Distinct())
            {
                userBook.SellerDeliveryMethods.Add(new UserBookDeliveryMethod { DeliveryMethod = d });
            }
            foreach (var p in updateUserBookDto.SellerPayMethods.Distinct())
            {
                userBook.SellerPayMethods.Add(new UserBookPayMethod { PayMethod = p });
            }
            if (wasListed && userBook.UserBookStatus != UserBookStatus.Listed)
                await _waitRepo.RemoveWaitlistAsync(id);  // 不再上架 → 取消排隊並通知
            await _context.SaveChangesAsync();
            return userBook;
        }

        public async Task<List<UserBook>?> GetAllAsync(int pageNum, int pageSize)
        {
            var bookModels = _context.UserBooks.Include(ub => ub.AppUser).Include(ub => ub.Book);
            if (bookModels == null) return null;
            var skipNum = (pageNum - 1) * pageSize;
            return await bookModels.Skip(skipNum).Take(pageSize).ToListAsync();
        }

        public async Task<UserBook?> GetBookByIdAsync(Guid id)
        {
            var bookModel = await _context.UserBooks
                                .Include(ub => ub.AppUser)
                                .Include(ub => ub.Book)
                                .Include(ub => ub.SellerPayMethods)
                                .Include(ub => ub.SellerDeliveryMethods)
                                .FirstOrDefaultAsync(b => b.Id == id);
            if (bookModel == null) return null;
            return bookModel;
        }

        public async Task<List<UserBook>?> GetBooksByAccountIdAsync(string accountId, UserBookStatusFilterDto query)
        {
            var books = _context.UserBooks.Include(b => b.Book)
                                            .Include(b => b.AppUser)
                                            .Where(b => b.AppUser!.AccountId == accountId)
                                            .AsQueryable();
            if (query.Status.HasValue)
            {
                books = books.Where(b => b.UserBookStatus == query.Status.Value);
            }
            return await books.ToListAsync();
        }

        public async Task<List<UserBook>?> GetBookSearchResult(string? title, string? author, string? sellerAccount, string? sellerDisplayName, BookCategory? bookCategory, string? isbn, string? keyword)
        {
            var userBooks = _context.UserBooks
                .Include(ub => ub.Book)
                .Include(ub => ub.AppUser)
                    .ThenInclude(au => au!.UserProfile)
                .AsQueryable();
            if (!string.IsNullOrWhiteSpace(title))
            {
                userBooks = userBooks.Where(b => b.Book!.Title.Contains(title));
            }
            if (!string.IsNullOrWhiteSpace(author))
            {
                userBooks = userBooks.Where(ub => ub.Book!.Author.Contains(author));
            }
            if (!string.IsNullOrWhiteSpace(sellerAccount))
            {
                userBooks = userBooks.Where(ub => ub.AppUser!.AccountId.Contains(sellerAccount));
            }
            if (!string.IsNullOrWhiteSpace(sellerDisplayName))
            {
                userBooks = userBooks.Where(ub => ub.AppUser!.UserProfile!.DisplayName.Contains(sellerDisplayName));
            }
            if (!string.IsNullOrWhiteSpace(isbn))
            {
                userBooks = userBooks.Where(ub => ub.Book!.ISBN == isbn);
            }
            if (bookCategory.HasValue)
            {
                userBooks = userBooks.Where(ub => ub.Book!.BookCategory == bookCategory);
            }
            if (!string.IsNullOrWhiteSpace(keyword))
            {
                userBooks = userBooks.Where(ub => ub.Book!.Description.Contains(keyword) || ub.Book.Title.Contains(keyword));
            }

            return await userBooks.ToListAsync();
        }

    }
}