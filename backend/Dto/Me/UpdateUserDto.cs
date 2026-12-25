using System;
using System.ComponentModel.DataAnnotations;

namespace backend.Dto.Me
{
    public class UpdateUserDto
    {
        /// <summary>
        /// 首次設定個人資料時可自選（小寫英數、底線、點，3–30 字）；設定完成後鎖定，之後必須與目前的 AccountId 相同。
        /// </summary>
        [Required]
        [RegularExpression(Util.Accounts.AccountIdPattern, ErrorMessage = "AccountId must be 3-30 characters: lowercase letters, digits, '_' or '.'.")]
        public string AccountId { get; set; } = string.Empty;

        [MaxLength(100)]
        public string InstagramAccount { get; set; } = string.Empty;
        [MaxLength(100)]
        public string ThreadsAccount { get; set; } = string.Empty;
        /// <summary>是否把重要通知寄到 email；沒有帶代表維持原設定</summary>
        public bool? EmailNotifications { get; set; }
        public UserProfileDto UserProfile { get; set; } = new UserProfileDto();
    }
}
