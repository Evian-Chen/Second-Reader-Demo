using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using backend.Dto.Me;
using backend.Model;

namespace backend.Mapper
{
    public static class MeMapper
    {
        public static PublicUserDto ToPublicUserDto(this AppUser appUser, bool showContact, bool isFollowing)
        {
            return new PublicUserDto
            {
                AccountId = appUser.AccountId,
                CreatedAt = appUser.CreatedAt,
                AvatarImageId = appUser.AvatarImageId,
                InstagramAccount = showContact ? appUser.InstagramAccount : null,
                ThreadsAccount = showContact ? appUser.ThreadsAccount : null,
                IsFollowing = isFollowing,
                UserProfile = appUser.UserProfile == null ? null : new UserProfileDto
                {
                    Bio = appUser.UserProfile.Bio,
                    DisplayName = appUser.UserProfile.DisplayName,
                    UpdatedAt = appUser.UserProfile.UpdatedAt,
                    FollowerCount = appUser.UserProfile.FollowerCount,
                    FollowingCount = appUser.UserProfile.FollowingCount
                }
            };
        }

        public static UserDto ToUserDto(this AppUser appUser)
        {
            return new UserDto
            {
                AccountId = appUser.AccountId,
                Email = appUser.Email,
                IsSuspicious = appUser.IsSuspicious,
                EmailNotifications = appUser.EmailNotificationsEnabled,
                CreatedAt = appUser.CreatedAt,
                AvatarImageId = appUser.AvatarImageId,
                InstagramAccount = appUser.InstagramAccount,
                ThreadsAccount = appUser.ThreadsAccount,
                UserProfile = appUser.UserProfile == null ? null : new UserProfileDto
                {
                    Bio = appUser.UserProfile.Bio,
                    DisplayName = appUser.UserProfile.DisplayName,
                    UpdatedAt = appUser.UserProfile.UpdatedAt,
                    FollowerCount = appUser.UserProfile.FollowerCount,
                    FollowingCount = appUser.UserProfile.FollowingCount
                }
            };
        }
    }
}