using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using backend.Dto.Me;
using backend.Model;

namespace backend.Interface
{
    public interface IUserRepository
    {
        /// <param name="viewer">目前登入者（可為 null），決定聯絡方式與 IsFollowing</param>
        Task<PublicUserDto> GetPublicUserAsync(string accountId, AppUser? viewer);
        Task<List<UserSearchResultDto>> SearchUsersAsync(string q, int pageNum, int pageSize, AppUser? viewer);
        Task<List<UserFollowDto>> GetAllFollowersAsync(string accountId);
        Task<List<UserFollowDto>> GetAllFollowingsAsync(string accountId);
    }
}
