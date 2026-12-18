using System;
using backend.Exceptions;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using backend.Dto.Book;
using backend.Dto.Comment;
using backend.Dto.Error;
using backend.Dto.GoogleBook;
using backend.Dto.UserBook;
using backend.Enums;
using backend.Interface;
using backend.Mapper;
using backend.Model;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace backend.Controller
{
    [Route("/api/comments")]
    [ProducesErrorResponseType(typeof(ApiErrorResponse))]
    [ApiController]
    public class CommentController : ControllerBase 
    {
        private readonly ICommentRepository _commRepo;
        public CommentController(ICommentRepository commRepo)
        {
            _commRepo = commRepo;            
        }

        private AppUser user => HttpContext.Items["AppUser"] as AppUser ?? throw new UnauthorizedException();

        /// <summary>
        /// 新增一筆留言
        /// </summary>
        /// <param name="commentDto"></param>
        /// <returns></returns>
        /// <exception cref="NotImplementedException"></exception>
        [HttpPost]
        [Authorize]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<CommentDto>> CreateComment([FromBody] CreateCommentDto createCommentDto)
        {
            var comment = await _commRepo.CreateCommentAsync(createCommentDto, user);
            return Ok(comment);
        }

        /// <summary>
        /// 編輯一筆留言內容（只有作者；已刪除的留言不可編輯）
        /// </summary>
        [HttpPut("{commentId:guid}")]
        [Authorize]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<CommentDto>> UpdateComment([FromRoute] Guid commentId, [FromBody] UpdateCommentDto updateCommentDto)
        {
            var updated = await _commRepo.UpdateCommentAsync(commentId, updateCommentDto, user);
            return Ok(updated);
        }

        /// <summary>
        /// 刪除一筆留言(soft delete)
        /// </summary>
        /// <param name="commentId"></param>
        /// <returns></returns>
        /// <exception cref="NotImplementedException"></exception>
        [HttpDelete("{commentId}")]
        [Authorize]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public async Task<ActionResult> DeleteComment([FromRoute] Guid commentId)
        {
            await _commRepo.DeleteCommentAsync(commentId, user);
            return NoContent();
        }

        /// 取得某 root comment 底下全部的回覆（child comment）
        [HttpGet("{rootId}/child-comments")]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<List<CommentDto>>> GetChildCommentsByRootId([FromRoute] Guid rootId)
        {
            var comments = await _commRepo.GetChildCommentsByRootIdAsync(rootId);
            return Ok(comments);
        }
    }
}