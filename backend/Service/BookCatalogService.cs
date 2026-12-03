using backend.Data;
using backend.Dto.GoogleBook;
using backend.Exceptions;
using backend.Interface;
using backend.Model;
using backend.Util;
using Microsoft.EntityFrameworkCore;

namespace backend.Service
{
    public interface IBookCatalogService
    {
        /// <summary>在書目（Book 表）內以書名 / 作者 / ISBN 搜尋（不分大小寫）</summary>
        Task<List<CatalogBookDto>> SearchAsync(string keyword, int limit);
        /// <summary>搜尋頁用：書名含關鍵字（不分大小寫），附目前上架數量，分頁、穩定排序</summary>
        Task<List<BookSearchResultDto>> SearchByTitlePagedAsync(string q, int pageNum, int pageSize);
        /// <summary>以 ISBN 取得書目；資料庫沒有就向 Google Books 查詢並建立（冪等）</summary>
        Task<CatalogBookDto> GetOrCreateByIsbnAsync(string isbn);
    }

    public class BookCatalogService : IBookCatalogService
    {
        private readonly ApplicationDBContext _context;
        private readonly IGoogleBookService _google;

        public BookCatalogService(ApplicationDBContext context, IGoogleBookService google)
        {
            _context = context;
            _google = google;
        }

        private static CatalogBookDto ToDto(Book b) => new()
        {
            Id = b.Id,
            Title = b.Title,
            Author = b.Author,
            ISBN = b.ISBN,
            BookCategory = b.BookCategory
        };

        public async Task<List<CatalogBookDto>> SearchAsync(string keyword, int limit)
        {
            keyword = keyword?.Trim() ?? string.Empty;
            if (keyword.Length == 0) return [];
            limit = Math.Clamp(limit, 1, 50);

            var pattern = "%" + keyword.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
            var books = await _context.Books.AsNoTracking()
                .Where(b => EF.Functions.ILike(b.Title, pattern, "\\")
                         || EF.Functions.ILike(b.Author, pattern, "\\")
                         || b.ISBN == keyword)
                .OrderBy(b => b.Title).Take(limit)
                .ToListAsync();
            return books.Select(ToDto).ToList();
        }

        public async Task<List<BookSearchResultDto>> SearchByTitlePagedAsync(string q, int pageNum, int pageSize)
        {
            q = q?.Trim() ?? string.Empty;
            if (q.Length == 0) return [];
            if (q.Length > 50)
                throw new BadRequestException(ErrorCodes.ValidationError, "Search keyword is too long (max 50).");
            pageNum = Math.Max(1, pageNum);
            pageSize = Math.Clamp(pageSize, 1, 100);

            var pattern = "%" + q.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
            return await _context.Books.AsNoTracking()
                .Where(b => EF.Functions.ILike(b.Title, pattern, "\\"))
                .OrderBy(b => b.Title).ThenBy(b => b.Id)
                .Skip((pageNum - 1) * pageSize).Take(pageSize)
                .Select(b => new BookSearchResultDto
                {
                    Id = b.Id,
                    Title = b.Title,
                    Author = b.Author,
                    ISBN = b.ISBN,
                    BookCategory = b.BookCategory,
                    ListedCount = _context.UserBooks.Count(ub => ub.BookId == b.Id && ub.UserBookStatus == Enums.UserBookStatus.Listed),
                })
                .ToListAsync();
        }

        public async Task<CatalogBookDto> GetOrCreateByIsbnAsync(string isbn)
        {
            isbn = new string(isbn.Where(char.IsLetterOrDigit).ToArray());  // 去掉連字號與空白
            if (isbn.Length is < 10 or > 20)
                throw new BadRequestException(ErrorCodes.ValidationError, "Invalid ISBN.");

            var existing = await _context.Books.AsNoTracking().FirstOrDefaultAsync(b => b.ISBN == isbn);
            if (existing != null) return ToDto(existing);

            var info = await _google.GetByIsbnAsync(isbn)
                ?? throw new NotFoundException(ErrorCodes.BookInfoNotFound, "No book information found for this ISBN.");

            var book = new Book
            {
                Title = info.Title.Length > 200 ? info.Title[..200] : info.Title,
                ISBN = isbn,
                Author = string.Join(", ", info.Authors) is { Length: > 200 } a ? a[..200] : string.Join(", ", info.Authors),
            };
            _context.Books.Add(book);
            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException ex) when (ex.IsUniqueViolation())
            {
                // 並發：別人剛好先建立了同一個 ISBN → 直接讀取那筆
                _context.Entry(book).State = EntityState.Detached;
                var created = await _context.Books.AsNoTracking().FirstAsync(b => b.ISBN == isbn);
                return ToDto(created);
            }
            return ToDto(book);
        }
    }
}
