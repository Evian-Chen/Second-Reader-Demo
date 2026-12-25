using System;
using backend.Exceptions;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using backend.Dto;
using backend.Dto.Book;
using backend.Dto.Error;
using backend.Dto.GoogleBook;
using backend.Dto.UserBook;
using backend.Enums;
using backend.Interface;
using backend.Mapper;
using backend.Service;
using backend.Model;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace backend.Controller
{
    [Route("/api/books")]
    [ProducesErrorResponseType(typeof(ApiErrorResponse))]
    [ApiController]
    public class BookController : ControllerBase
    {
        private readonly IBooksRepository _booksRepo;
        private readonly IAppUserService _userService;
        private readonly IOcrService _ocrService;
        private readonly IGoogleBookService _googleService;
        private readonly IBookCatalogService _catalog;
        private readonly IImageRepository _images;
        private AppUser user => HttpContext.Items["AppUser"] as AppUser ?? throw new UnauthorizedException();

        public BookController(IBooksRepository booksRepo, IAppUserService userService, IOcrService ocrService, IGoogleBookService googleService, IBookCatalogService catalog, IImageRepository images)
        {
            _images = images;
            _catalog = catalog;
            _booksRepo = booksRepo;
            _userService = userService;
            _ocrService = ocrService;
            _googleService = googleService;
        }

        /// <summary>
        /// 取得所有書籍
        /// </summary>
        /// <returns></returns>
        [HttpGet]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<List<UserBookSummaryDto>>> GetAllBooks([FromQuery] int pageNum = 1, [FromQuery] int pageSize = 10)
        {
            return Ok(await _booksRepo.GetAllAsync(pageNum, pageSize));
        }

        /// <summary>
        /// 搜尋書目（Book 表），給發文時選書用
        /// </summary>
        [HttpGet("catalog")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<List<CatalogBookDto>>> SearchCatalog([FromQuery] string keyword, [FromQuery] int limit = 20)
        {
            return Ok(await _catalog.SearchAsync(keyword, limit));
        }

        /// <summary>
        /// 搜尋頁用：書名含關鍵字的書目，附目前上架數量（分頁）
        /// </summary>
        [HttpGet("catalog/search")]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<List<BookSearchResultDto>>> SearchCatalogPaged([FromQuery] string? q, [FromQuery] int pageNum = 1, [FromQuery] int pageSize = 20)
        {
            return Ok(await _catalog.SearchByTitlePagedAsync(q ?? string.Empty, pageNum, pageSize));
        }

        /// <summary>
        /// 用關鍵字搜尋 Google Books（本站書目找不到時使用）；選定後以 ISBN 呼叫 POST catalog 建立書目
        /// </summary>
        [HttpGet("catalog/external")]
        [Authorize]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<List<GoogleBookResultDto>>> SearchExternalCatalog([FromQuery] string? keyword, [FromQuery] int limit = 10)
        {
            if (keyword?.Length > 50) throw new BadRequestException(ErrorCodes.ValidationError, "Search keyword is too long (max 50).");
            return Ok(await _googleService.SearchAsync(keyword ?? string.Empty, limit));
        }

        /// <summary>
        /// 以 ISBN 取得書目；資料庫沒有時向 Google Books 查詢並建立（冪等）
        /// </summary>
        [HttpPost("catalog")]
        [Authorize]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<CatalogBookDto>> GetOrCreateCatalogBook([FromBody] AddCatalogBookDto dto)
        {
            return Ok(await _catalog.GetOrCreateByIsbnAsync(dto.ISBN));
        }

        /// <summary>
        /// 取得特定使用者的上架書籍
        /// </summary>
        /// <param name="accountId">使用者帳號</param>
        /// <param name="query">篩選書籍的狀態</param>
        /// <returns></returns>
        [HttpGet("{accountId}")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<List<UserBookSummaryDto>>> GetBooksByAccountId([FromRoute] string accountId, [FromQuery] UserBookStatusFilterDto query)
        {
            var viewer = HttpContext.Items["AppUser"] as AppUser;
            return Ok(await _booksRepo.GetBooksByAccountIdAsync(accountId, query, viewer));
        }

        /// <summary>
        /// 使用 ID 取得書
        /// </summary>
        /// <param name="id">書本 ID</param>
        /// <returns></returns>
        [HttpGet("{id:guid}")]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<UserBookListingDetailDto>> GetBookById([FromRoute] Guid id)
        {
            var viewer = HttpContext.Items["AppUser"] as AppUser;
            var book = await _booksRepo.GetDetailAsync(id, viewer)
                ?? throw new NotFoundException(ErrorCodes.BookNotFound, "Book not found.");
            return Ok(book);
        }

        /// <summary>
        /// 用 ID 更新一本已上架書籍
        /// </summary>
        /// <param name="id">書的 ID</param>
        /// <param name="updateUserBookDto">書的更新內容（全覆蓋）</param>
        /// <returns></returns>
        [HttpPut("{id:guid}")]
        [Authorize]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<UserBookListingDetailDto>> EditUserBookById([FromRoute] Guid id, [FromBody] UpdateUserBookDto updateUserBookDto)
        {
            // 不允許更改書本身的內容，因為書籍在上架時就會被放入資料庫（TODO: 加入驗證書籍存在的機制）
            _ = await _booksRepo.EditUserBookById(id, user, updateUserBookDto)
                ?? throw new NotFoundException(ErrorCodes.BookNotFound, "Book not found.");
            return Ok(await _booksRepo.GetDetailAsync(id, user));
        }

        /// <summary>
        /// 用 ID 下架一本書
        /// </summary>
        /// <param name="id">書的 ID</param>
        /// <param name="hard">是否連帶刪除資料庫的書籍資料</param>
        /// <returns></returns>
        [HttpDelete("{id:guid}")]
        [Authorize]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<UserBookSummaryDto>> DeleteBookById([FromRoute] Guid id, [FromQuery] bool? hard)
        {
            var book = await _booksRepo.DeleteBookByIdAsync(id, user, hard)
                ?? throw new NotFoundException(ErrorCodes.BookNotFound, "Book not found.");
            return Ok(book.ToUserBookSummaryDto());
        }

        /// <summary>
        /// 加一張書況照片（每本最多 3 張，僅賣家、且書未在交易中）；回傳這本書目前所有照片的 Id
        /// </summary>
        [HttpPost("{id:guid}/photos")]
        [Consumes("multipart/form-data")]
        [Authorize]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<List<Guid>>> AddPhoto([FromRoute] Guid id, [FromForm] ImageUploadForm form)
        {
            return Ok(await _images.AddBookPhotoAsync(id, user, form.Image));
        }

        /// <summary>
        /// 刪除一張書況照片；回傳剩下的照片 Id
        /// </summary>
        [HttpDelete("{id:guid}/photos/{photoId:guid}")]
        [Authorize]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<List<Guid>>> RemovePhoto([FromRoute] Guid id, [FromRoute] Guid photoId)
        {
            return Ok(await _images.RemoveBookPhotoAsync(id, photoId, user));
        }

        /// <summary>
        /// 用關鍵字查詢書籍
        /// </summary>
        /// <param name="title"></param>
        /// <param name="author"></param>
        /// <param name="sellerAccount"></param>
        /// <param name="sellerDisplayName"></param>
        /// <param name="BookCategory"></param>
        /// <param name="isbn"></param>
        /// <returns></returns>
        [HttpGet("search")]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<List<UserBookSummaryDto>>> GetBookSearchResult([FromQuery] string? title, [FromQuery] string? author, [FromQuery] string? sellerAccount, [FromQuery] string? sellerDisplayName, [FromQuery] BookCategory? bookCategory, [FromQuery] string? isbn, [FromQuery] string? keyword, [FromQuery] int pageNum = 1, [FromQuery] int pageSize = 50)
        {
            return Ok(await _booksRepo.SearchAsync(title, author, sellerAccount, sellerDisplayName, bookCategory, isbn, keyword, pageNum, pageSize));
        }

        /// <summary>
        /// 上架一或多本書
        /// </summary>
        /// <param name="uploadDtos">書籍資訊，UserBookId 不需填寫</param>
        /// <returns></returns>
        /// <exception cref="UnauthorizedAccessException"></exception>
        [HttpPost]
        [Authorize]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<UploadUserBooksResultDto>> UploadBooks([FromBody] List<UploadUserBooksDto> uploadDtos)
        {
            var appUser = user;
            if (uploadDtos == null || uploadDtos.Count == 0) throw new BadRequestException(ErrorCodes.NoBookToUpload, "No book to upload.");

            return Ok(await _userService.CreateUserBookAsync(uploadDtos, appUser));
        }

        /// <summary>
        /// 透過照片自動填寫書籍資訊
        /// </summary>
        /// <param name="ocrIsbnForm">包含 ISBN 的照片</param>
        /// <returns></returns>
        [HttpPost("isbn")]
        [Consumes("multipart/form-data")]
        [Authorize]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<GoogleBookResultDto>> PrefillBooksInfoByIsbn([FromForm] OcrIsbnForm ocrIsbnForm)
        {
            // 會回傳預填好的 Book 內容，前端填入 UI，等使用者確定要上傳再去打 POST api/books
            var isbn = await _ocrService.ExtractIsbnAsync(ocrIsbnForm.Img);
            if (isbn == null) throw new BadRequestException(ErrorCodes.BookIsbnNotExtracted, "ISBN can not be extracted from the image.");
            var googleResult = await _googleService.GetByIsbnAsync(isbn)
                ?? throw new NotFoundException(ErrorCodes.BookInfoNotFound, "No book information found for this ISBN.");
            return Ok(googleResult);
        }
    }
}