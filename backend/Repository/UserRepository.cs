using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using backend.Data;
using backend.Dto.Me;
using backend.Exceptions;
using backend.Interface;
using backend.Mapper;
using backend.Model;
using backend.Util;
using Microsoft.EntityFrameworkCore;

namespace backend.Repository
{
    public class UserRepository : IUserRepository
    {
        public const int MaxSearchLength = 50;
        private readonly ApplicationDBContext _context;
        public UserRepository(ApplicationDBContext context)
        {
            _context = context;
        }

        public async Task<List<UserFollowDto>> GetAllFollowersAsync(string accountId, int pageNum = 1, int pageSize = 50)
        {
            var id = await GetUserIdAsync(accountId);
            return await ProjectFollows(_context.UserFollows.Where(uf => uf.FollowedId == id), pageNum, pageSize);
        }

        public async Task<List<UserFollowDto>> GetAllFollowingsAsync(string accountId, int pageNum = 1, int pageSize = 50)
        {
            var id = await GetUserIdAsync(accountId);
            return await ProjectFollows(_context.UserFollows.Where(uf => uf.FollowerId == id), pageNum, pageSize);
        }

        private async Task<Guid> GetUserIdAsync(string accountId) =>
            await _context.AppUsers.Where(u => u.AccountId == accountId).Select(u => (Guid?)u.Id).FirstOrDefaultAsync()
            ?? throw new NotFoundException(ErrorCodes.UserNotFound, "No such account id exists.");

        private static Task<List<UserFollowDto>> ProjectFollows(IQueryable<UserFollow> query, int pageNum, int pageSize)
        {
            pageNum = Math.Max(1, pageNum);
            pageSize = Math.Clamp(pageSize, 1, 100);
            return query.AsNoTracking()
                .OrderByDescending(f => f.CreatedAt).ThenBy(f => f.FollowerId).ThenBy(f => f.FollowedId)
                .Skip((pageNum - 1) * pageSize).Take(pageSize)
                .Select(f => new UserFollowDto
                {
                    FollowerId = f.FollowerId,
                    FollowedId = f.FollowedId,
                    FollowerAccountId = f.Follower!.AccountId,
                    FollowedAccountId = f.Followed!.AccountId,
                    FollowerAvatarImageId = f.Follower.AvatarImageId,
                    FollowedAvatarImageId = f.Followed.AvatarImageId,
                    CreatedAt = f.CreatedAt,
                    FollowerDisplayName = f.Follower!.UserProfile != null ? f.Follower.UserProfile.DisplayName : string.Empty,
                    FollowedDisplayName = f.Followed!.UserProfile != null ? f.Followed.UserProfile.DisplayName : string.Empty,
                })
                .ToListAsync();
        }

        public async Task<PublicUserDto> GetPublicUserAsync(string accountId, AppUser? viewer)
        {
            // 個人資料、追蹤狀態、授權與三個數字用同一句 SQL 取得（原本要六趟資料庫往返）
            var viewerId = viewer?.Id ?? Guid.Empty;
            var row = await _context.AppUsers.AsNoTracking()
                .Where(u => u.AccountId == accountId)
                .Select(u => new
                {
                    User = u,
                    Profile = u.UserProfile,
                    HasGrant = _context.ContactGrants.Any(g => (g.UserAId == viewerId && g.UserBId == u.Id)
                                                            || (g.UserBId == viewerId && g.UserAId == u.Id)),
                    IsFollowing = _context.UserFollows.Any(f => f.FollowerId == viewerId && f.FollowedId == u.Id),
                    // 數字直接從資料表算，沒有建立個人資料的使用者也正確
                    Posts = _context.ReadingPosts.Count(p => p.AuthorId == u.Id),
                    Followers = _context.UserFollows.Count(f => f.FollowedId == u.Id),
                    Followings = _context.UserFollows.Count(f => f.FollowerId == u.Id),
                })
                .FirstOrDefaultAsync()
                ?? throw new NotFoundException(ErrorCodes.UserNotFound, "No such account id exists.");

            // 聯絡方式：本人，或雙方曾經成立買賣（ContactGrant）才公開；email 任何情況都不對他人公開
            row.User.UserProfile = row.Profile;
            var isSelf = viewer != null && viewer.Id == row.User.Id;
            var dto = row.User.ToPublicUserDto(showContact: isSelf || row.HasGrant, isFollowing: row.IsFollowing);
            dto.PostCount = row.Posts;
            dto.FollowerCount = row.Followers;
            dto.FollowingCount = row.Followings;
            return dto;
        }

        public async Task<List<UserSearchResultDto>> SearchUsersAsync(string q, int pageNum, int pageSize, AppUser? viewer)
        {
            q = q?.Trim() ?? string.Empty;
            if (q.Length == 0) return [];
            if (q.Length > MaxSearchLength)
                throw new BadRequestException(ErrorCodes.ValidationError, $"Search keyword is too long (max {MaxSearchLength}).");
            pageNum = Math.Max(1, pageNum);
            pageSize = Math.Clamp(pageSize, 1, 100);

            var escaped = SearchKeyword.Escape(q);
            var contains = SearchKeyword.Contains(q);
            var prefix = escaped + "%";
            var viewerId = viewer?.Id ?? Guid.Empty;

            return await _context.AppUsers.AsNoTracking()
                .Where(u => EF.Functions.ILike(u.AccountId, contains, "\\")
                         || (u.UserProfile != null && EF.Functions.ILike(u.UserProfile.DisplayName, contains, "\\")))
                // 完全相符 > 前綴相符 > 其他；同級依 AccountId（穩定分頁）
                .OrderBy(u => EF.Functions.ILike(u.AccountId, escaped, "\\")
                              || (u.UserProfile != null && EF.Functions.ILike(u.UserProfile.DisplayName, escaped, "\\")) ? 0
                            : EF.Functions.ILike(u.AccountId, prefix, "\\")
                              || (u.UserProfile != null && EF.Functions.ILike(u.UserProfile.DisplayName, prefix, "\\")) ? 1
                            : 2)
                .ThenBy(u => u.AccountId)
                .Skip((pageNum - 1) * pageSize).Take(pageSize)
                .Select(u => new UserSearchResultDto
                {
                    AccountId = u.AccountId,
                    AvatarImageId = u.AvatarImageId,
                    DisplayName = u.UserProfile != null ? u.UserProfile.DisplayName : string.Empty,
                    Bio = u.UserProfile != null ? u.UserProfile.Bio : string.Empty,
                    FollowerCount = u.UserProfile != null ? u.UserProfile.FollowerCount : 0,
                    FollowingCount = u.UserProfile != null ? u.UserProfile.FollowingCount : 0,
                    IsFollowing = _context.UserFollows.Any(f => f.FollowerId == viewerId && f.FollowedId == u.Id),
                })
                .ToListAsync();
        }
    }
}
