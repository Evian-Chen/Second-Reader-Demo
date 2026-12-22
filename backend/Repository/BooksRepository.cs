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
using backend.Util;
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
            userBook.BookCondition = updateUserBookDto.BookCondition;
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

        /// <summary>市集列表只顯示上架中的書；新上架在前，CreatedAt 相同時以 Id 排序（翻頁才穩定）。</summary>
        public Task<List<UserBookSummaryDto>> GetAllAsync(int pageNum, int pageSize)
            => PageAsync(Listed(), pageNum, pageSize);

        private IQueryable<UserBook> Listed() => _context.UserBooks.Where(ub => ub.UserBookStatus == UserBookStatus.Listed);

        private static IQueryable<UserBook> Ordered(IQueryable<UserBook> query) =>
            query.OrderByDescending(ub => ub.CreatedAt).ThenBy(ub => ub.Id);

        private static Task<List<UserBookSummaryDto>> PageAsync(IQueryable<UserBook> query, int pageNum, int pageSize)
        {
            pageNum = Math.Max(1, pageNum);
            pageSize = Math.Clamp(pageSize, 1, 100);
            return Ordered(query).Skip((pageNum - 1) * pageSize).Take(pageSize)
                .AsNoTracking().Select(BooksMapper.SummaryProjection).ToListAsync();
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

        public Task<List<UserBookSummaryDto>> GetBooksByAccountIdAsync(string accountId, UserBookStatusFilterDto query, AppUser? viewer)
        {
            // 本人可看到自己所有狀態的書；其他人（含未登入）只看得到上架中的
            var isOwner = viewer != null && viewer.AccountId == accountId;
            var books = (isOwner ? _context.UserBooks : Listed()).Where(b => b.AppUser!.AccountId == accountId);
            if (query.Status.HasValue)
            {
                books = books.Where(b => b.UserBookStatus == query.Status.Value);
            }
            return Ordered(books).AsNoTracking().Select(BooksMapper.SummaryProjection).ToListAsync();
        }

        public Task<List<UserBookSummaryDto>> SearchAsync(string? title, string? author, string? sellerAccount, string? sellerDisplayName, BookCategory? bookCategory, string? isbn, string? keyword, int pageNum, int pageSize)
        {
            title = SearchKeyword.Validate(title);
            author = SearchKeyword.Validate(author);
            sellerAccount = SearchKeyword.Validate(sellerAccount);
            sellerDisplayName = SearchKeyword.Validate(sellerDisplayName);
            keyword = SearchKeyword.Validate(keyword);

            var userBooks = Listed();
            if (title != null)
            {
                var pattern = SearchKeyword.Contains(title);
                userBooks = userBooks.Where(ub => EF.Functions.ILike(ub.Book!.Title, pattern, "\\"));
            }
            if (author != null)
            {
                var pattern = SearchKeyword.Contains(author);
                userBooks = userBooks.Where(ub => EF.Functions.ILike(ub.Book!.Author, pattern, "\\"));
            }
            if (sellerAccount != null)
            {
                var pattern = SearchKeyword.Contains(sellerAccount);
                userBooks = userBooks.Where(ub => EF.Functions.ILike(ub.AppUser!.AccountId, pattern, "\\"));
            }
            if (sellerDisplayName != null)
            {
                var pattern = SearchKeyword.Contains(sellerDisplayName);
                userBooks = userBooks.Where(ub => EF.Functions.ILike(ub.AppUser!.UserProfile!.DisplayName, pattern, "\\"));
            }
            if (!string.IsNullOrWhiteSpace(isbn))
            {
                var normalized = Isbn.Normalize(isbn);
                userBooks = userBooks.Where(ub => ub.Book!.ISBN == normalized);
            }
            if (bookCategory.HasValue)
            {
                userBooks = userBooks.Where(ub => ub.Book!.BookCategory == bookCategory);
            }
            if (keyword != null)
            {
                var pattern = SearchKeyword.Contains(keyword);
                userBooks = userBooks.Where(ub => EF.Functions.ILike(ub.Book!.Title, pattern, "\\")
                                               || EF.Functions.ILike(ub.Book!.Description, pattern, "\\"));
            }

            return PageAsync(userBooks, pageNum, pageSize);
        }
    }
}
