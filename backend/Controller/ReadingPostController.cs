using System;
using backend.Exceptions;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using backend.Dto.Comment;
using backend.Dto.Error;
using backend.Dto.ReadingPost;
using backend.Interface;
using backend.Mapper;
using backend.Model;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore.Metadata.Internal;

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

        public ReadingPostController(IReadingPostRepository postRepo, ICommentRepository commentRepo)
        {
            _postRepo = postRepo;
            _commentRepo = commentRepo;
        }

        /// <summary>
        /// 取得所有的閱讀貼文
        /// </summary>
        /// <returns></returns>
        [HttpGet]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<List<ReadingPostDto>?>> GetAll()
        {
            var posts = await _postRepo.GetAllAsync() ?? [];
            return Ok(posts);
        }

        /// <summary>
        /// 取得某使用者的所有貼文
        /// </summary>
        /// <param name="accountId"></param>
        /// <returns></returns>
        [HttpGet("{accountId}")]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<List<ReadingPostDto>>> GetAllByAccountId([FromRoute] string accountId)
        {
            var posts = await _postRepo.GetAllByAccountIdAsync(accountId) ?? [];
            return Ok(posts);
        }

        /// <summary>
        /// 取得特定一筆貼文
        /// </summary>
        /// <param name="id"></param>
        /// <returns></returns>
        [HttpGet("{id:guid}")]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<ReadingPostDto>> GetPostById([FromRoute] Guid id)
        {
            var post = await _postRepo.GetPostByIdAsync(id)
                ?? throw new NotFoundException(ErrorCodes.PostNotFound, "Post not found.");
            return Ok(post.ToReadingPostDto());
        }

        /// <summary>
        /// 按或取消一筆貼文的讚
        /// </summary>
        /// <param name="id"></param>
        /// <param name="likePostDto"></param>
        /// <returns></returns>
        [HttpPut("{id:guid}/like")]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<ReadingPostDto>> LikePostById([FromRoute] Guid id, [FromBody] LikePostDto likePostDto)
        {
            var addedPost = await _postRepo.LikePostByIdAsync(id, likePostDto)
                ?? throw new NotFoundException(ErrorCodes.PostNotFound, "Post not found.");
            return Ok(addedPost.ToReadingPostDto());
        }

        /// <summary>
        /// 發布一則貼文
        /// </summary>
        /// <param name="postDto"></param>
        /// <returns></returns>
        /// <exception cref="UnauthorizedAccessException"></exception>
        [HttpPost]
        [Authorize]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<ReadingPostDto>> CreatePost([FromBody] CreateReadingPostDto postDto)
        {

            var appUser = HttpContext.Items["AppUser"] as AppUser ?? throw new UnauthorizedException();
            var createdPost = await _postRepo.CreatePostAsync(postDto, appUser)
                ?? throw new InvalidOperationException("Failed to create the post.");
            return Ok(createdPost.ToReadingPostDto());
        }

        /// <summary>
        /// 刪除一則貼文
        /// </summary>
        /// <param name="id"></param>
        /// <returns></returns>
        [HttpDelete("{id:guid}")]
        [Authorize]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<IActionResult> DeletePostById([FromRoute] Guid id)
        {
            _ = await _postRepo.DeletePostByIdAsync(id, user)
                ?? throw new NotFoundException(ErrorCodes.PostNotFound, "Post not found.");
            return Ok();
        }

        /// <summary>
        /// 更改一則貼文的內容
        /// </summary>
        /// <param name="id"></param>
        /// <param name="postDto"></param>
        /// <returns></returns>
        /// <exception cref="UnauthorizedAccessException"></exception>
        [HttpPut("{id:guid}")]
        [Authorize]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<ReadingPostDto>> UpdatePostById([FromRoute] Guid id, [FromBody] CreateReadingPostDto postDto)
        {
            var appUser = HttpContext.Items["AppUser"] as AppUser ?? throw new UnauthorizedException();
            var updated = await _postRepo.UpdatePostByIdAsync(id, postDto, appUser)
                ?? throw new NotFoundException(ErrorCodes.PostNotFound, "Post not found.");
            return Ok(updated.ToReadingPostDto());
        }

        /// <summary>
        /// 用關鍵字尋找貼文
        /// </summary>
        /// <param name="keyword"></param>
        /// <returns></returns>
        [HttpGet("search")]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<List<ReadingPostDto>>> SearchPostsByKeyWords([FromQuery] string keyword)
        {
            var posts = await _postRepo.SearchByKeyWordsAsync(keyword) ?? [];
            return Ok(posts);
        }

        /// <summary>
        /// 取得某篇 post 的所有 root comments
        /// </summary>
        /// <param name="postId"></param>
        /// <returns></returns>
        [HttpGet("{postId}/comments")]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<List<CommentDto>>> GetRootCommentsByPostId([FromRoute] Guid postId)
        {
            var comments = await _commentRepo.GetRootCommentsByPostIdAsync(postId);
            return Ok(comments);
        }
    }
}