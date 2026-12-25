using System;

namespace backend.Dto.Me
{
    /// <summary>他人可看到的使用者資料。不含 email；IG / Threads 只有本人或有買賣關係時才有值（否則為 null）。</summary>
    public class PublicUserDto
    {
        public string AccountId { get; set; } = string.Empty;
        public Guid? AvatarImageId { get; set; }
        public DateTime CreatedAt { get; set; }
        public string? InstagramAccount { get; set; }
        public string? ThreadsAccount { get; set; }
        public UserProfileDto? UserProfile { get; set; }
        /// <summary>登入者是否已追蹤此人（未登入為 false）</summary>
        public bool IsFollowing { get; set; }
        public int PostCount { get; set; }
        public int FollowerCount { get; set; }
        public int FollowingCount { get; set; }
    }

    /// <summary>使用者搜尋結果（不含任何聯絡資訊）</summary>
    public class UserSearchResultDto
    {
        public string AccountId { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public string Bio { get; set; } = string.Empty;
        public Guid? AvatarImageId { get; set; }
        public int FollowerCount { get; set; }
        public int FollowingCount { get; set; }
        public bool IsFollowing { get; set; }
    }
}
