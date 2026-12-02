using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace backend.Dto.Me
{
    public class UserProfileDto
    {
        [System.ComponentModel.DataAnnotations.MaxLength(500)]
        public string Bio { get; set; } = string.Empty;
        [System.ComponentModel.DataAnnotations.MaxLength(50)]
        public string DisplayName { get; set; } = string.Empty;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
        public int FollowerCount { get; set; }
        public int FollowingCount { get; set; }
    }
}