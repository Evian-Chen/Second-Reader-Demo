using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using backend.Dto.Book;
using backend.Dto.UserBook;
using backend.Enums;
using backend.Model;

namespace backend.Interface
{
    public interface IBooksRepository
    {
        Task<UserBook?> GetBookByIdAsync(Guid id);  // 點進去該本書的詳細資訊
        Task<UserBook?> DeleteBookByIdAsync(Guid id, AppUser user, bool? hard);
        Task<UserBook?> EditUserBookById(Guid id, AppUser user, UpdateUserBookDto updateUserBookDto);
        Task<List<UserBookSummaryDto>> SearchAsync(string? title, string? author, string? sellerAccount, string? sellerDisplayName, BookCategory? bookCategory, string? isbn, string? keyword, int pageNum, int pageSize);
        Task<List<UserBookSummaryDto>> GetAllAsync(int pageNum, int pageSize);
        /// <summary>非本人只回上架中的書</summary>
        Task<List<UserBookSummaryDto>> GetBooksByAccountIdAsync(string accountId, UserBookStatusFilterDto query, AppUser? viewer);
    }
}