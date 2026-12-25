using backend.Data;
using backend.Dto.Error;
using backend.Exceptions;
using backend.Util;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace backend.Controller
{
    public class SearchSummaryDto
    {
        public int Posts { get; set; }
        public int Books { get; set; }
        public int Users { get; set; }
    }

    [Route("api/search")]
    [ApiController]
    [ProducesErrorResponseType(typeof(ApiErrorResponse))]
    public class SearchController : ControllerBase
    {
        private const int MaxLength = 50;
        private readonly ApplicationDBContext _context;

        public SearchController(ApplicationDBContext context) => _context = context;

        /// <summary>搜尋頁三個分頁各自的總筆數；比對條件與各分頁的搜尋 API 相同</summary>
        [HttpGet("summary")]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<SearchSummaryDto>> Summary([FromQuery] string? q)
        {
            q = q?.Trim() ?? string.Empty;
            if (q.Length == 0) return new SearchSummaryDto();
            if (q.Length > MaxLength)
                throw new BadRequestException(ErrorCodes.ValidationError, $"Search keyword is too long (max {MaxLength}).");

            var pattern = SearchKeyword.Contains(q);
            // 三個 COUNT 併成一句 SQL，只跑一趟資料庫往返（借 AppUser 的任一列當來源；沒有任何使用者就等於沒有內容）
            var summary = await _context.AppUsers.AsNoTracking().OrderBy(u => u.Id).Take(1)
                .Select(_ => new SearchSummaryDto
                {
                    Posts = _context.ReadingPosts.Count(p =>
                        EF.Functions.ILike(p.Title, pattern, "\\") ||
                        EF.Functions.ILike(p.Content, pattern, "\\") ||
                        (p.Book != null && EF.Functions.ILike(p.Book.Title, pattern, "\\"))),
                    Books = _context.Books.Count(b => EF.Functions.ILike(b.Title, pattern, "\\")),
                    Users = _context.AppUsers.Count(u =>
                        EF.Functions.ILike(u.AccountId, pattern, "\\") ||
                        (u.UserProfile != null && EF.Functions.ILike(u.UserProfile.DisplayName, pattern, "\\"))),
                })
                .FirstOrDefaultAsync();
            return summary ?? new SearchSummaryDto();
        }
    }
}
