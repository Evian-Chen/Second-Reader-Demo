using System.Collections.Generic;
using System.Threading.Tasks;
using backend.Dto.Error;
using backend.Dto.Me;
using backend.Interface;
using backend.Model;
using Microsoft.AspNetCore.Mvc;

namespace backend.Controller
{
    [Route("api/users")]
    [ApiController]
    [ProducesErrorResponseType(typeof(ApiErrorResponse))]
    public class UserController : ControllerBase
    {
        private readonly IUserRepository _userRepo;
        /// <summary>公開端點；有帶 token 時才有 AppUser</summary>
        private AppUser? viewer => HttpContext.Items["AppUser"] as AppUser;

        public UserController(IUserRepository userRepo)
        {
            _userRepo = userRepo;
        }

        /// <summary>
        /// 搜尋使用者（帳號或顯示名稱含關鍵字，不分大小寫；不回傳聯絡資訊）
        /// </summary>
        // 字面路由 "search" 優先於 {accountId}；"search" 也是保留帳號，不會與真實帳號衝突
        [HttpGet("search")]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<List<UserSearchResultDto>>> Search([FromQuery] string? q, [FromQuery] int pageNum = 1, [FromQuery] int pageSize = 20)
        {
            return Ok(await _userRepo.SearchUsersAsync(q ?? string.Empty, pageNum, pageSize, viewer));
        }

        /// <summary>
        /// 取得使用者公開資料（無 email；IG / Threads 僅本人或有買賣關係者可見）
        /// </summary>
        [HttpGet("{accountId}")]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<PublicUserDto>> GetUserInfo([FromRoute] string accountId)
        {
            return await _userRepo.GetPublicUserAsync(accountId, viewer);
        }

        [HttpGet("{accountId}/followers")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<List<UserFollowDto>>> GetAllFollowers([FromRoute] string accountId, [FromQuery] int pageNum = 1, [FromQuery] int pageSize = 50)
        {
            return await _userRepo.GetAllFollowersAsync(accountId, pageNum, pageSize);
        }

        [HttpGet("{accountId}/followings")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<List<UserFollowDto>>> GetAllFollowings([FromRoute] string accountId, [FromQuery] int pageNum = 1, [FromQuery] int pageSize = 50)
        {
            return await _userRepo.GetAllFollowingsAsync(accountId, pageNum, pageSize);
        }
    }
}
