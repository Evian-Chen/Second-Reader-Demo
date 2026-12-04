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
                // 其他資料表以 AccountId 字串關聯（例如歡迎通知），第一次改名時一併轉移，避免對不上。
                await _context.Notifications.Where(n => n.ReceiverAccountId == oldAccountId)
                    .ExecuteUpdateAsync(s => s.SetProperty(n => n.ReceiverAccountId, newAccountId));
                await _context.Notifications.Where(n => n.ActorAccountId == oldAccountId)
                    .ExecuteUpdateAsync(s => s.SetProperty(n => n.ActorAccountId, newAccountId));
                await _context.Comments.Where(c => c.AuthorId == user.Id)
                    .ExecuteUpdateAsync(s => s.SetProperty(c => c.AuthorAccountId, newAccountId));
                await _context.UserFollows.Where(f => f.FollowerId == user.Id)
                    .ExecuteUpdateAsync(s => s.SetProperty(f => f.FollowerAccountId, newAccountId));
                await _context.UserFollows.Where(f => f.FollowedId == user.Id)
                    .ExecuteUpdateAsync(s => s.SetProperty(f => f.FollowedAccountId, newAccountId));
                await _context.OrderItems.Where(o => o.SellerAccountIdSnapshot == oldAccountId)
                    .ExecuteUpdateAsync(s => s.SetProperty(o => o.SellerAccountIdSnapshot, newAccountId));
            }

            await tx.CommitAsync();
            return user;
        }

        public async Task<UserFollowDto> FollowByUserIdAsync(AppUser user, string accountId)
        {
            var follwed = await _context.AppUsers.Include(u => u.UserProfile).FirstOrDefaultAsync(u => u.AccountId == accountId) ?? throw new NotFoundException(ErrorCodes.UserNotFound, "No such account id exists.");
            if (follwed.Id == user.Id) throw new ConflictException(ErrorCodes.CannotFollowSelf, "Can not follow yourself.");
            if (user.UserProfile == null || follwed.UserProfile == null) throw new ConflictException(ErrorCodes.ProfileRequired, "Both users must complete their profile first.");
            var existing = await _context.UserFollows.FirstOrDefaultAsync(uf => uf.FollowerId == user.Id && uf.FollowedId == follwed.Id);
            if (existing == null)
            {
                user.UserProfile!.FollowingCount++;

                follwed.UserProfile!.FollowerCount++;

                var userFollow = new UserFollow
                {
                    FollowerId = user.Id,
                    FollowedId = follwed.Id,
                    FollowerAccountId = user.AccountId,
                    FollowedAccountId = follwed.AccountId,
                    CreatedAt = DateTime.UtcNow
                };
                await _context.UserFollows.AddAsync(userFollow);
                await _notiRepo.NotifyUserFollowedAsync(user, follwed);

                try
                {
                    await _context.SaveChangesAsync();
                }
                catch (DbUpdateException ex) when (ex.IsUniqueViolation())
                {
                    // 並發的重複追蹤：複合主鍵擋下來，視為已追蹤（冪等）
                    _context.ChangeTracker.Clear();
                    var dup = await _context.UserFollows.AsNoTracking()
                        .FirstAsync(uf => uf.FollowerId == user.Id && uf.FollowedId == follwed.Id);
                    return dup.ToUserFollowDto();
                }
                return userFollow.ToUserFollowDto();
            }
            return existing.ToUserFollowDto();
        }

        public async Task UnfollowByUserIdAsync(AppUser user, string accountId)
        {
            var following = await _context.AppUsers.Include(u => u.UserProfile).FirstOrDefaultAsync(u => u.AccountId == accountId) ?? throw new NotFoundException(ErrorCodes.UserNotFound, "No such account id exists.");
            var existing = await _context.UserFollows.FirstOrDefaultAsync(uf => uf.FollowerId == user.Id && uf.FollowedId == following.Id)
                            ?? throw new NotFoundException(ErrorCodes.FollowNotFound, "Follow relationship not found.");

            if (user.UserProfile != null) user.UserProfile.FollowingCount = Math.Max(0, user.UserProfile.FollowingCount - 1);
            if (following.UserProfile != null) following.UserProfile.FollowerCount = Math.Max(0, following.UserProfile.FollowerCount - 1);

            _context.UserFollows.Remove(existing);
            await _context.SaveChangesAsync();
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
            user.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();
            return user;
        }
    }
}
