using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace backend.Model
{
    /// <summary>
    /// 使用者上傳的圖片（書況照片或頭像）。內容不可變：更換圖片是新增一筆再刪掉舊的，所以網址可以永久快取。
    /// 查詢列表時不要整筆載入（Data 是圖片內容），只取 Id。
    /// </summary>
    [Table("Image")]
    public class Image
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public Guid OwnerId { get; set; }  // FK -> AppUser
        /// <summary>書況照片所屬的書；頭像為 null</summary>
        public Guid? UserBookId { get; set; }  // FK -> UserBook
        public int SortOrder { get; set; }
        [MaxLength(20)]
        public string ContentType { get; set; } = string.Empty;
        public byte[] Data { get; set; } = [];
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
