using System;
using System.ComponentModel.DataAnnotations.Schema;
using backend.Enums;

namespace backend.Model
{
    /// <summary>
    /// 站內通知。只存「類型 + 參數」，不存任何自然語言文字：
    /// 文案與導向連結由前端依 <see cref="NotificationType"/> 與 <see cref="ParamsJson"/> 在使用者的語系下組出。
    /// </summary>
    [Table("Notification")]
    public class Notification
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public Guid ReceiverId { get; set; }  // FK -> AppUser
        public AppUser? Receiver { get; set; }
        /// <summary>觸發通知的人（買家 / 賣家 / 留言者…）；系統通知為 null</summary>
        public Guid? ActorId { get; set; }  // FK -> AppUser
        public AppUser? Actor { get; set; }
        public NotificationType NotificationType { get; set; }
        /// <summary>JSON 物件（camelCase 鍵），內容依類型而定，見 MeNotificationRepository</summary>
        [Column(TypeName = "jsonb")]
        public string ParamsJson { get; set; } = "{}";
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? ReadAt { get; set; }
        public bool UnRead { get; set; } = true;
    }
}
