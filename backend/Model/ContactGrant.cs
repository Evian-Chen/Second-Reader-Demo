using System;
using System.ComponentModel.DataAnnotations.Schema;

namespace backend.Model
{
    /// <summary>
    /// 買賣雙方互相公開聯絡方式（Instagram / Threads）的永久授權。
    /// 一對使用者只會有一列：兩人的 Id 依大小排序後存成 (UserAId &lt; UserBId)，
    /// 複合主鍵 → 天然冪等，且沒有解除機制。
    /// </summary>
    [Table("ContactGrant")]
    public class ContactGrant
    {
        public Guid UserAId { get; set; }
        public Guid UserBId { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        /// <summary>把兩個使用者 Id 排成固定順序（小的在前）。</summary>
        public static (Guid A, Guid B) Order(Guid x, Guid y) => x.CompareTo(y) <= 0 ? (x, y) : (y, x);
    }
}
