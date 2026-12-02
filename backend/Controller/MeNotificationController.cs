using System;
using backend.Exceptions;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using backend.Dto.Error;
using backend.Dto.Notification;
using backend.Enums;
using backend.Interface;
using backend.Model;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace backend.Controller
{
    [Route("/api/me/notification")]
    [ProducesErrorResponseType(typeof(ApiErrorResponse))]
    [ApiController]
    public class MeNotificationController : ControllerBase
    {
        private readonly IMeNotificationRepository _notiRepo;
        public MeNotificationController(IMeNotificationRepository notiRepo)
        {
            _notiRepo = notiRepo;
        }
        private AppUser user => HttpContext.Items["AppUser"] as AppUser ?? throw new UnauthorizedException();

        /// <summary>
        /// 取得所有站內通知
        /// </summary>
        /// <param name="UnReadOnly">是否只取得未讀訊息</param>
        /// <returns></returns>
        /// <exception cref="UnauthorizedAccessException"></exception>
        [HttpGet]
        [Authorize]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<List<NotificationDto>>> GetNotification([FromQuery] bool UnReadOnly)
        {
            // 取得通知（篩選未讀或不篩選拿全部）

            var notifications = await _notiRepo.GetNotificationAsync(UnReadOnly, user) ?? [];
            return Ok(notifications);
        }

        /// <summary>
        /// 取得特定一筆通知詳細資料
        /// </summary>
        /// <param name="id"></param>
        /// <returns></returns>
        /// <exception cref="UnauthorizedAccessException"></exception>
        [HttpGet("{id:guid}")]
        [Authorize]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<NotificationDto>> GetNotificationById([FromRoute] Guid id)
        {
            // 取得特定一筆通知，並且將其改成已讀 
            var notification = await _notiRepo.GetNotificationByIdAsync(user, id)
                ?? throw new NotFoundException(ErrorCodes.NotificationNotFound, "Notification not found.");
            return Ok(notification);
        }

        /// <summary>
        /// 將所有通知已讀
        /// </summary>
        /// <returns></returns>
        /// <exception cref="UnauthorizedAccessException"></exception>
        [HttpPost("read-all")]
        [Authorize]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<IActionResult> ReadAllNotifications()
        {
            await _notiRepo.ReadAllAsync(user);
            return NoContent();
        }
    }
}