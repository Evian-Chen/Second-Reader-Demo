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
            return new SearchSummaryDto
            {
                Posts = await _context.ReadingPosts.CountAsync(p =>
                    EF.Functions.ILike(p.Title, pattern, "\\") ||
                    EF.Functions.ILike(p.Content, pattern, "\\") ||
                    (p.Book != null && EF.Functions.ILike(p.Book.Title, pattern, "\\"))),
                Books = await _context.Books.CountAsync(b => EF.Functions.ILike(b.Title, pattern, "\\")),
                Users = await _context.AppUsers.CountAsync(u =>
                    EF.Functions.ILike(u.AccountId, pattern, "\\") ||
                    (u.UserProfile != null && EF.Functions.ILike(u.UserProfile.DisplayName, pattern, "\\"))),
            };
        }
    }
}
