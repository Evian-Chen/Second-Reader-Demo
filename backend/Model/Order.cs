using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;
using System.Threading.Tasks;
using backend.Enums;

namespace backend.Model
{
    [Table("Order")]
    public class Order
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public OrderStatus OrderStatus { get; set; } = OrderStatus.PendingSellerConfirm;
        public int TotalAmount { get; set; } = 0;
        public List<OrderItem> OrderItems { get; set; } = new List<OrderItem>();
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

        /// <summary>買家結帳時留給賣家的備註（整張訂單共用）</summary>
        [MaxLength(500)]
        public string Note { get; set; } = string.Empty;

        public Guid BuyerId { get; set; }
        public AppUser? Buyer { get; set; }
    }
}