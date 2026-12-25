using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace backend.Dto.Me
{
    public class UserFollowDto
    {
        public Guid FollowerId { get; set; }
        public Guid FollowedId { get; set; }
        public string FollowerAccountId { get; set; }
        public string FollowedAccountId { get; set; }
        /// <summary>沒有建立個人資料時為空字串</summary>
        public string FollowerDisplayName { get; set; } = string.Empty;
        public string FollowedDisplayName { get; set; } = string.Empty;
        public Guid? FollowerAvatarImageId { get; set; }
        public Guid? FollowedAvatarImageId { get; set; }
        public DateTime CreatedAt { get; set; }
    }
}