using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using backend.Dto.Order;
using backend.Model;

namespace backend.Mapper
{
    public static class OrderMapper
    {
        public static OrderItemDto ToOrderItemDtoFromOrderItem(this OrderItem item)
        {
            return new OrderItemDto
            {
                Id = item.Id,
                OrderId = item.OrderId,
                UserBookId = item.UserBookId,
                OrderItemStatus = item.OrderItemStatus,

                Price = item.Price,
                BookCondition = item.BookConditionSnapshot,
                BuyerPayMethod = item.BuyerPayMethodSnapshot,
                BuyerDeliveryMethod = item.BuyerDeliveryMethodSnapshot,
                SellerAccountId = item.SellerAccountIdSnapshot,

                BookTitle = item.BookTitleSnapshot,
                BookIsbn = item.BookIsbnSnapshot,
                BookAuthor = item.BookAuthorSnapshot,
                Note = item.Order?.Note ?? string.Empty,
            };
        }

        public static OrderDto ToOrderDtoFromOrder(this Order order)
        {
            return new OrderDto
            {
                OrderId = order.Id,
                OrderItems = order.OrderItems.OrderBy(o => o.BookTitleSnapshot).ThenBy(o => o.Id).Select(o => o.ToOrderItemDtoFromOrderItem()).ToList(),
                CreatedAt = order.CreatedAt
            };
        }
    }
}
