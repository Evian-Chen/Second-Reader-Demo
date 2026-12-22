using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace backend.Model
{
    public class UserFollow
    {
        public Guid FollowerId { get; set; }
        public Guid FollowedId { get; set; }
        public AppUser? Follower { get; set; }
        public AppUser? Followed { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}