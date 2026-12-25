using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using backend.Dto.UserBook;
using backend.Enums;

namespace backend.Dto.Order
{
    public class OrderItemDto
    {
        public Guid Id { get; set; }
        public Guid OrderId { get; set; }
        public Guid UserBookId { get; set; }
        public OrderItemStatus OrderItemStatus { get; set; }

        // snapshot
        public int Price { get; set; }
        public BookCondition BookCondition { get; set; }
        public PayMethod BuyerPayMethod { get; set; }
        public DeliveryMethod BuyerDeliveryMethod { get; set; }
        public string SellerAccountId { get; set; } = string.Empty;

        public string BookTitle { get; set; } = string.Empty;
        public string BookIsbn { get; set; } = string.Empty;
        public string BookAuthor { get; set; } = string.Empty;

        /// <summary>買家的訂單備註；沒有填寫為空字串</summary>
        public string Note { get; set; } = string.Empty;

        /// <summary>交易對方的聯絡方式（買家看到賣家、賣家看到買家）。雙方還沒成立過買賣時為 null。</summary>
        public OrderContactDto? Contact { get; set; }
    }

    public class OrderContactDto
    {
        public string AccountId { get; set; } = string.Empty;
        public string InstagramAccount { get; set; } = string.Empty;
        public string ThreadsAccount { get; set; } = string.Empty;
    }
}
