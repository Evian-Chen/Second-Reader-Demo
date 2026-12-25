using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;
using System.Threading.Tasks;
using backend.Enums;

namespace backend.Model
{
    [Table("UserBook")]
    public class UserBook
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public BookCondition BookCondition { get; set; }
        public ICollection<UserBookPayMethod> SellerPayMethods { get; set; } = new List<UserBookPayMethod>();
        public ICollection<UserBookDeliveryMethod> SellerDeliveryMethods { get; set; } = new List<UserBookDeliveryMethod>();
        /// <summary>書況照片（最多 <see cref="Repository.ImageRepository.MaxPhotosPerBook"/> 張，依 SortOrder 排序，第一張當封面）</summary>
        public ICollection<Image> Photos { get; set; } = new List<Image>();
        public int Price { get; set; } = 0;
        public UserBookStatus UserBookStatus { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

        // 並發權杖（對應 Postgres 系統欄位 xmin，每次更新自動變動）。
        // 狀態轉換時若資料已被其他請求修改，SaveChanges 會丟 DbUpdateConcurrencyException（→ 409）。
        public uint Version { get; set; }

        public AppUser? AppUser { get; set; }
        public Guid BookId { get; set; }  // FK
        public Book? Book { get; set; }
        public Guid? OrderId { get; set; }  // FK
        public Order? Order { get; set; }
    }

    public class UserBookPayMethod
    {
        public Guid UserBookId { get; set; }  // FK
        public UserBook? UserBook { get; set; }

        public PayMethod PayMethod { get; set; }
    }

    public class UserBookDeliveryMethod
    {
        public Guid UserBookId { get; set; }  // FK
        public UserBook? UserBook { get; set; }

        public DeliveryMethod DeliveryMethod { get; set; }
    }
}