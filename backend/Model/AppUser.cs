using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;
using System.Threading.Tasks;

namespace backend.Model
{
    [Table("AppUser")]
    public class AppUser
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        [Required]
        [MaxLength(100)]
        public string ClerkUserId { get; set; } = string.Empty;  // clerk 自動生成的，作為身分憑證，查詢時使用 accountId
        [Required]
        [MaxLength(50)]
        public string AccountId { get; set; } = string.Empty;
        [Required]
        [EmailAddress]
        [MaxLength(320)]
        public string Email { get; set; } = string.Empty;
        public bool IsSuspicious { get; set; } = false;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

        // 暫時，在有聊天室之前，先讓使用者提供自己的聯繫方式
        public string InstagramAccount { get; set; } = string.Empty;
        public string ThreadsAccount { get; set; } = string.Empty;

        /// <summary>頭像（<see cref="Image"/> 的 Id）；null 代表沒有上傳。刻意不設外鍵：Image 已經以 OwnerId 指向使用者，避免互相參照</summary>
        public Guid? AvatarImageId { get; set; }

        /// <summary>是否把重要的通知（訂單、排隊遞補）同時寄到 email</summary>
        public bool EmailNotificationsEnabled { get; set; } = true;

        public UserProfile? UserProfile { get; set; } = null;  // navigation property
    }
}