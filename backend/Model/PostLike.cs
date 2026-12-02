using System.ComponentModel.DataAnnotations.Schema;

namespace backend.Model
{
    /// <summary>
    /// 貼文按讚紀錄。(UserId, PostId) 為複合主鍵 → 每人每篇最多一個讚。
    /// 取消讚＝直接刪除該列（沒有狀態欄位）。
    /// </summary>
    [Table("PostLike")]
    public class PostLike
    {
        public Guid UserId { get; set; }
        public AppUser? User { get; set; }

        public Guid PostId { get; set; }
        public ReadingPost? ReadingPost { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
