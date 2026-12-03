using System;
using backend.Enums;
using Newtonsoft.Json.Linq;

namespace backend.Dto.Notification
{
    public class NotificationDto
    {
        public Guid Id { get; set; }
        public NotificationType NotificationType { get; set; }
        public string ActorAccountId { get; set; } = string.Empty;
        /// <summary>依類型而定的參數（例如 orderItemId、userBookId、bookTitle、postId…），前端用來組文案與連結</summary>
        public JObject Params { get; set; } = new();
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? ReadAt { get; set; }
        public bool UnRead { get; set; }
    }
}
