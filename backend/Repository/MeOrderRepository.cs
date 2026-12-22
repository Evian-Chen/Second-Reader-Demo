using backend.Exceptions;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using backend.Data;
using backend.Domain.StateMachines;
using backend.Dto.Order;
using backend.Enums;
using backend.Interface;
using backend.Mapper;
using backend.Model;
using Microsoft.EntityFrameworkCore;

namespace backend.Repository
{
    public class MeOrderRepository : IMeOrderRepository
    {
        private readonly ApplicationDBContext _context;
        private readonly IMeNotificationRepository _notiRepo;
        public MeOrderRepository(ApplicationDBContext context, IMeNotificationRepository notiRepo)
        {
            _context = context;
            _notiRepo = notiRepo;
        }

        public async Task<OrderItemDto?> CompleteOrderItemByIdAsync(AppUser user, Guid orderItemId)
        {
            // 買家確認收貨：更改 orderItem 狀態、userbook 狀態、發送站內通知、重新推導整張訂單狀態
            var item = await _context.OrderItems
                .Include(o => o.UserBook).ThenInclude(ub => ub!.AppUser)
                .Include(o => o.Order).ThenInclude(o => o!.Buyer)
                .FirstOrDefaultAsync(o => o.Id == orderItemId && o.Order!.BuyerId == user.Id);
            if (item == null) return null;

            OrderStateMachine.EnsureOpen(item.Order!.OrderStatus);
            if (item.OrderItemStatus != OrderItemStatus.SellerSent)
                throw new ConflictException(ErrorCodes.OrderItemInvalidStatus, "Seller should send the item first (status must be SellerSent).");

            return await _context.RunInTransactionAsync(async () =>
            {
                await _context.TransitionOrderItemAsync(item.Id, OrderItemStatus.SellerSent, OrderItemStatus.Completed);
                await _context.TransitionUserBookAsync(item.UserBookId, UserBookStatus.InProgress, UserBookStatus.Completed);
                await _context.RefreshOrderStatusAsync(item.OrderId);  // 所有項目都結束 → 訂單 Completed
                await _notiRepo.CompleteOrderItemFromBuyerAsync(user, item.UserBookId, item.Id);
                await _context.SaveChangesAsync();
                return (OrderItemDto?)item.ToOrderItemDtoFromOrderItem();
            });
        }

        public async Task<List<OrderDto>> GetAllOrderAsync(AppUser user)
        {
            var orderList = await _context.Orders.AsNoTracking().Include(o => o.OrderItems)
                .Where(o => o.BuyerId == user.Id)
                .OrderByDescending(o => o.CreatedAt).ThenBy(o => o.Id)
                .ToListAsync();
            List<OrderDto> result = [.. orderList.Select(o => o.ToOrderDtoFromOrder())];
            var sellerByItem = orderList.SelectMany(o => o.OrderItems).ToDictionary(i => i.Id, i => i.SellerId);
            await _context.FillContactsAsync(user.Id, [.. result.SelectMany(o => o.OrderItems).Select(i => (i, sellerByItem[i.Id]))]);
            return result;
        }

        public async Task<OrderDto?> GetOrderByIdAsync(AppUser user, Guid orderId)
        {
            // 只有買家本人能看自己的訂單；不是自己的一律當作不存在，避免洩漏資源是否存在
            var order = await _context.Orders.AsNoTracking().Include(o => o.OrderItems)
                .FirstOrDefaultAsync(o => o.Id == orderId && o.BuyerId == user.Id);
            if (order == null) return null;
            var dto = order.ToOrderDtoFromOrder();
            var sellerByItem = order.OrderItems.ToDictionary(i => i.Id, i => i.SellerId);
            await _context.FillContactsAsync(user.Id, [.. dto.OrderItems.Select(i => (i, sellerByItem[i.Id]))]);
            return dto;
        }

        public async Task<OrderItemDto?> GetOrderItemByIdAsync(AppUser user, Guid orderItemId)
        {
            // 訂單項目只有買家或賣家本人能看
            var item = await _context.OrderItems.AsNoTracking().Include(oi => oi.Order)
                .FirstOrDefaultAsync(oi => oi.Id == orderItemId && (oi.Order!.BuyerId == user.Id || oi.SellerId == user.Id));
            if (item == null) return null;
            var dto = item.ToOrderItemDtoFromOrderItem();
            await _context.FillContactsAsync(user.Id, [(dto, item.SellerId == user.Id ? item.Order!.BuyerId : item.SellerId)]);
            return dto;
        }
    }
}
