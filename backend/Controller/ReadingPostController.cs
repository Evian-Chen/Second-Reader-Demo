using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using backend.Dto.Comment;
using backend.Dto.Error;
using backend.Dto.ReadingPost;
using backend.Exceptions;
using backend.Interface;
using backend.Model;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace backend.Controller
{
    [Route("/api/reading-posts")]
    [ProducesErrorResponseType(typeof(ApiErrorResponse))]
    [ApiController]
    public class ReadingPostController : ControllerBase
    {
        private readonly IReadingPostRepository _postRepo;
        private readonly ICommentRepository _commentRepo;
        private AppUser user => HttpContext.Items["AppUser"] as AppUser ?? throw new UnauthorizedException();
        /// <summary>未登入也能看貼文；有帶 token 時才會有 AppUser（用來計算 LikedByMe）</summary>
        private AppUser? viewer => HttpContext.Items["AppUser"] as AppUser;

        public ReadingPostController(IReadingPostRepository postRepo, ICommentRepository commentRepo)
        {
            _postRepo = postRepo;
            _commentRepo = commentRepo;
        }

        /// <summary>
        /// 取得閱讀貼文（新到舊，分頁）
        /// </summary>
        [HttpGet]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<List<ReadingPostDto>>> GetAll([FromQuery] int pageNum = 1, [FromQuery] int pageSize = 50)
        {
            return Ok(await _postRepo.GetAllAsync(pageNum, pageSize, viewer));
        }

        /// <summary>
        /// 取得某使用者的貼文（分頁）
        /// </summary>
        [HttpGet("{accountId}")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<List<ReadingPostDto>>> GetAllByAccountId([FromRoute] string accountId, [FromQuery] int pageNum = 1, [FromQuery] int pageSize = 50)
        {
            return Ok(await _postRepo.GetAllByAccountIdAsync(accountId, pageNum, pageSize, viewer));
        }

        /// <summary>
        /// 取得提到某本書（書目）的貼文（分頁）
        /// </summary>
        [HttpGet("book/{bookId:guid}")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<List<ReadingPostDto>>> GetByBookId([FromRoute] Guid bookId, [FromQuery] int pageNum = 1, [FromQuery] int pageSize = 50)
        {
            return Ok(await _postRepo.GetByBookIdAsync(bookId, pageNum, pageSize, viewer));
        }

        /// <summary>
        /// 取得特定一筆貼文
        /// </summary>
        [HttpGet("{id:guid}")]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<ReadingPostDto>> GetPostById([FromRoute] Guid id)
        {
            var post = await _postRepo.GetPostByIdAsync(id, viewer)
                ?? throw new NotFoundException(ErrorCodes.PostNotFound, "Post not found.");
            return Ok(post);
        }

        /// <summary>
        /// 按讚（冪等：已經按過再按一次不會重複累計）
        /// </summary>
        [HttpPut("{id:guid}/like")]
        [Authorize]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<ReadingPostDto>> LikePost([FromRoute] Guid id)
        {
            var post = await _postRepo.LikePostAsync(id, user)
                ?? throw new NotFoundException(ErrorCodes.PostNotFound, "Post not found.");
            return Ok(post);
        }

        /// <summary>
        /// 取消讚（冪等：沒按過讚再取消不會減少）
        /// </summary>
        [HttpDelete("{id:guid}/like")]
        [Authorize]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<ReadingPostDto>> UnlikePost([FromRoute] Guid id)
        {
            var post = await _postRepo.UnlikePostAsync(id, user)
                ?? throw new NotFoundException(ErrorCodes.PostNotFound, "Post not found.");
            return Ok(post);
        }

        /// <summary>
        /// 發布一則貼文（可附 BookId 關聯書目）
        /// </summary>
        [HttpPost]
        [Authorize]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<ReadingPostDto>> CreatePost([FromBody] CreateReadingPostDto postDto)
        {
            return Ok(await _postRepo.CreatePostAsync(postDto, user));
        }

        /// <summary>
        /// 刪除一則貼文（只有作者）
        /// </summary>
        [HttpDelete("{id:guid}")]
        [Authorize]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<IActionResult> DeletePostById([FromRoute] Guid id)
        {
            if (!await _postRepo.DeletePostByIdAsync(id, user))
                throw new NotFoundException(ErrorCodes.PostNotFound, "Post not found.");
            return Ok();
        }

        /// <summary>
        /// 更改一則貼文的內容（只有作者；全覆蓋，未帶 BookId 代表移除書目關聯）
        /// </summary>
        [HttpPut("{id:guid}")]
        [Authorize]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<ReadingPostDto>> UpdatePostById([FromRoute] Guid id, [FromBody] CreateReadingPostDto postDto)
        {
            var updated = await _postRepo.UpdatePostByIdAsync(id, postDto, user)
                ?? throw new NotFoundException(ErrorCodes.PostNotFound, "Post not found.");
            return Ok(updated);
        }

        /// <summary>
        /// 用關鍵字尋找貼文（標題、內文、書名；不分大小寫；分頁）
        /// </summary>
        [HttpGet("search")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<List<ReadingPostDto>>> SearchPostsByKeyWords([FromQuery] string keyword, [FromQuery] int pageNum = 1, [FromQuery] int pageSize = 50)
        {
            return Ok(await _postRepo.SearchByKeyWordsAsync(keyword, pageNum, pageSize, viewer));
        }

        /// <summary>
        /// 取得某篇 post 的 root comments（依時間，分頁）
        /// </summary>
        [HttpGet("{postId:guid}/comments")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<List<CommentDto>>> GetRootCommentsByPostId([FromRoute] Guid postId, [FromQuery] int pageNum = 1, [FromQuery] int pageSize = 50)
        {
            return Ok(await _commentRepo.GetRootCommentsByPostIdAsync(postId, pageNum, pageSize));
        }
    }
}
