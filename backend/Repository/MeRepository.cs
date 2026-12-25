using backend.Exceptions;
using System;
using Npgsql;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using backend.Data;
using backend.Dto.Me;
using backend.Interface;
using backend.Mapper;
using backend.Model;
using backend.Util;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace backend.Repository
{
    public class MeRepository : IMeRepository
    {
        private readonly ApplicationDBContext _context;
        private readonly IMeNotificationRepository _notiRepo;
        public MeRepository(ApplicationDBContext context, IMeNotificationRepository notiRepo)
        {
            _context = context;
            _notiRepo = notiRepo;
        }

        public async Task<AppUser?> FirstTimeUpdateUserInfoAsync(AppUser user, UpdateUserDto updateUserDto)
        {
            // 首次設定：可保留系統產生的隨機 AccountId，或改成自己的；設定完成後 AccountId 鎖定。
            var oldAccountId = user.AccountId;
            var newAccountId = updateUserDto.AccountId;
            var accountIdChanged = !string.Equals(oldAccountId, newAccountId, StringComparison.Ordinal);

            if (accountIdChanged)
            {
                if (Util.Accounts.Reserved.Contains(newAccountId))
                    throw new BadRequestException(ErrorCodes.AccountIdReserved, "This AccountId is reserved.");

                var taken = await _context.AppUsers.AnyAsync(x => x.AccountId == newAccountId && x.Id != user.Id);
                if (taken) return null;  // controller 轉成 409 ACCOUNT_ID_TAKEN
            }

            await using var tx = await _context.Database.BeginTransactionAsync();

            var userProfile = new UserProfile
            {
                Bio = updateUserDto.UserProfile.Bio,
                DisplayName = updateUserDto.UserProfile.DisplayName,
                UpdatedAt = DateTime.UtcNow
            };
            user.UserProfile = userProfile;
            user.AccountId = newAccountId;
            user.InstagramAccount = updateUserDto.InstagramAccount;
            user.ThreadsAccount = updateUserDto.ThreadsAccount;
            user.EmailNotificationsEnabled = updateUserDto.EmailNotifications ?? user.EmailNotificationsEnabled;
            user.UpdatedAt = DateTime.UtcNow;
            await _context.UserProfiles.AddAsync(userProfile);

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
            {
                return null;  // 與別人同時搶同一個 AccountId
            }

            if (accountIdChanged)
            {
                // 關聯一律用 Guid；只有訂單上的賣家帳號快照需要跟著更新
                await _context.OrderItems.Where(o => o.SellerId == user.Id)
                    .ExecuteUpdateAsync(s => s.SetProperty(o => o.SellerAccountIdSnapshot, newAccountId));
            }

            await tx.CommitAsync();
            return user;
        }

        public async Task<UserFollowDto> FollowByUserIdAsync(AppUser user, string accountId)
        {
            var followed = await _context.AppUsers.Include(u => u.UserProfile).FirstOrDefaultAsync(u => u.AccountId == accountId)
                           ?? throw new NotFoundException(ErrorCodes.UserNotFound, "No such account id exists.");
            if (followed.Id == user.Id) throw new ConflictException(ErrorCodes.CannotFollowSelf, "Can not follow yourself.");
            if (user.UserProfile == null || followed.UserProfile == null) throw new ConflictException(ErrorCodes.ProfileRequired, "Both users must complete their profile first.");

            await _context.RunInTransactionAsync(async () =>
            {
                // 複合主鍵保證冪等：只有真的新增了一列才調整計數；計數用資料庫端原子更新
                var inserted = await _context.Database.ExecuteSqlInterpolatedAsync(
                    $@"INSERT INTO ""UserFollows"" (""FollowerId"", ""FollowedId"", ""CreatedAt"") VALUES ({user.Id}, {followed.Id}, {DateTime.UtcNow}) ON CONFLICT DO NOTHING");
                if (inserted == 0) return;

                await _context.UserProfiles.Where(p => p.UserId == user.Id)
                    .ExecuteUpdateAsync(s => s.SetProperty(p => p.FollowingCount, p => p.FollowingCount + 1));
                await _context.UserProfiles.Where(p => p.UserId == followed.Id)
                    .ExecuteUpdateAsync(s => s.SetProperty(p => p.FollowerCount, p => p.FollowerCount + 1));
                await _notiRepo.NotifyUserFollowedAsync(user, followed);
                await _context.SaveChangesAsync();
            });

            return await _context.UserFollows.AsNoTracking()
                .Where(f => f.FollowerId == user.Id && f.FollowedId == followed.Id)
                .Select(f => new UserFollowDto
                {
                    FollowerId = f.FollowerId,
                    FollowedId = f.FollowedId,
                    FollowerAccountId = f.Follower!.AccountId,
                    FollowedAccountId = f.Followed!.AccountId,
                    FollowerAvatarImageId = f.Follower.AvatarImageId,
                    FollowedAvatarImageId = f.Followed.AvatarImageId,
                    CreatedAt = f.CreatedAt
                })
                .FirstAsync();
        }

        public async Task UnfollowByUserIdAsync(AppUser user, string accountId)
        {
            var followed = await _context.AppUsers.AsNoTracking().FirstOrDefaultAsync(u => u.AccountId == accountId)
                           ?? throw new NotFoundException(ErrorCodes.UserNotFound, "No such account id exists.");

            await _context.RunInTransactionAsync(async () =>
            {
                var removed = await _context.UserFollows
                    .Where(f => f.FollowerId == user.Id && f.FollowedId == followed.Id)
                    .ExecuteDeleteAsync();
                if (removed == 0) throw new NotFoundException(ErrorCodes.FollowNotFound, "Follow relationship not found.");

                await _context.UserProfiles.Where(p => p.UserId == user.Id && p.FollowingCount > 0)
                    .ExecuteUpdateAsync(s => s.SetProperty(p => p.FollowingCount, p => p.FollowingCount - 1));
                await _context.UserProfiles.Where(p => p.UserId == followed.Id && p.FollowerCount > 0)
                    .ExecuteUpdateAsync(s => s.SetProperty(p => p.FollowerCount, p => p.FollowerCount - 1));
            });
        }

        public async Task<AppUser?> UpdateUserInfoAsync(AppUser user, UpdateUserDto updateUserDto)
        {
            // AccountId 在首次設定後鎖定
            if (!string.Equals(user.AccountId, updateUserDto.AccountId, StringComparison.Ordinal))
                throw new ConflictException(ErrorCodes.AccountIdLocked, "AccountId can not be changed after the initial profile setup.");

            // 呼叫端（MeController）已確認 user.UserProfile 不是 null（非首次設定）
            user.UserProfile!.Bio = updateUserDto.UserProfile.Bio;
            user.UserProfile.DisplayName = updateUserDto.UserProfile.DisplayName;
            user.UserProfile.UpdatedAt = DateTime.UtcNow;
            user.InstagramAccount = updateUserDto.InstagramAccount;
            user.ThreadsAccount = updateUserDto.ThreadsAccount;
            user.EmailNotificationsEnabled = updateUserDto.EmailNotifications ?? user.EmailNotificationsEnabled;
            user.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();
            return user;
        }
    }
}
