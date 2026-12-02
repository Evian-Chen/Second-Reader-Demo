using backend.Exceptions;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using backend.Data;
using backend.Dto.Me;
using backend.Interface;
using backend.Mapper;
using backend.Model;
using Clerk.BackendAPI.Models.Components;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace backend.Repository
{
    public class MeRepository : IMeRepository
    {
        private readonly ApplicationDBContext _context;
        public MeRepository(ApplicationDBContext context)
        {
            _context = context;
        }

        public async Task<AppUser?> FirstTimeUpdateUserInfoAsync(AppUser user, UpdateUserDto updateUserDto)
        {
            var existing = await _context.AppUsers.FirstOrDefaultAsync(x => x.AccountId == updateUserDto.AccountId && x.Id != user.Id);
            if (existing != null)  // 已經存在有相同的 accountId, accountId 不可重複
            {
                return null;
            }

            var userProfile = new UserProfile
            {
                Bio = updateUserDto.UserProfile.Bio,
                DisplayName = updateUserDto.UserProfile.DisplayName,
                UpdatedAt = DateTime.UtcNow
            };
            user.UserProfile = userProfile;
            user.AccountId = updateUserDto.AccountId;
            user.Email = updateUserDto.Email;
            user.InstagramAccount = updateUserDto.InstagramAccount;
            user.ThreadsAccount = updateUserDto.ThreadsAccount;
            await _context.UserProfiles.AddAsync(userProfile);
            await _context.SaveChangesAsync();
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

                await _context.SaveChangesAsync();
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
            var existing = await _context.AppUsers.FirstOrDefaultAsync(x => x.AccountId == updateUserDto.AccountId && x.Id != user.Id);
            if (existing != null)  // 已經存在有相同的 accountId, accountId 不可重複
            {
                return null;
            }
            // meController 已經檢查 user.UserProfile 不會是 null (非初次登入)
            if (user.UserProfile != null)
            {
                user.UserProfile.Bio = updateUserDto.UserProfile.Bio;
                user.UserProfile.DisplayName = updateUserDto.UserProfile.DisplayName;
                user.UserProfile.UpdatedAt = DateTime.UtcNow;
            }
            user.AccountId = updateUserDto.AccountId;
            user.Email = updateUserDto.Email;
            user.InstagramAccount = updateUserDto.InstagramAccount;
            user.ThreadsAccount = updateUserDto.ThreadsAccount;
            await _context.SaveChangesAsync();
            return user;
        }
    }
}