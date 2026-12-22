using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;
using System.Threading.Tasks;
using backend.Enums;

namespace backend.Model
{
    [Table("OrderItem")]
    public class OrderItem
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public int Price { get; set; }
        public OrderItemStatus OrderItemStatus { get; set; }

        public Guid OrderId { get; set; }  // FK
        public Order? Order { get; set; }
        public Guid UserBookId { get; set; }  // FK
        public UserBook? UserBook { get; set; }

        // ===== snapshot 欄位 =====
        public string BookTitleSnapshot { get; set; } = string.Empty;
        public string BookIsbnSnapshot { get; set; } = string.Empty;
        public string BookAuthorSnapshot { get; set; } = string.Empty;

        public BookCondition BookConditionSnapshot { get; set; }

        public PayMethod BuyerPayMethodSnapshot { get; set; }
        public DeliveryMethod BuyerDeliveryMethodSnapshot { get; set; }

        public string SellerAccountIdSnapshot { get; set; } = string.Empty;  // 顯示用；授權與查詢一律用 SellerId

        public Guid SellerId { get; set; }  // FK -> AppUser
        public AppUser? Seller { get; set; }
    }
}