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
    public class MeSalesRepository : IMeSalesRepository
    {
        private readonly ApplicationDBContext _context;
        private readonly IMeNotificationRepository _notiRepo;
        private readonly IWaitlistRepository _waitRepo;
        public MeSalesRepository(ApplicationDBContext context, IMeNotificationRepository notiRepo, IWaitlistRepository waitRepo)
        {
            _context = context;
            _notiRepo = notiRepo;
            _waitRepo = waitRepo;
        }

        /// <summary>賣家自己的訂單項目（含書、買家、所屬訂單）；不是自己的一律當作不存在。</summary>
        private Task<OrderItem?> LoadOwnSaleItemAsync(AppUser seller, Guid id) =>
            _context.OrderItems
                .Include(o => o.UserBook).ThenInclude(ub => ub!.AppUser)
                .Include(o => o.Order).ThenInclude(o => o!.Buyer)
                .FirstOrDefaultAsync(o => o.Id == id && o.SellerId == seller.Id);

        public async Task<OrderItemDto?> AcceptSaleItemByIdAsync(AppUser user, Guid id)
        {
            // 賣家接受買家的訂單 => 更改 orderItem 狀態、userbook 狀態、發送站內通知
            var item = await LoadOwnSaleItemAsync(user, id);
            if (item == null) return null;
            OrderStateMachine.EnsureOpen(item.Order!.OrderStatus);
            OrderItemStateMachine.Instance.EnsureTransition(item.OrderItemStatus, OrderItemStatus.Accepted);

            return await _context.RunInTransactionAsync(async () =>
            {
                await _context.TransitionOrderItemAsync(item.Id, OrderItemStatus.Pending, OrderItemStatus.Accepted);
                await _context.TransitionUserBookAsync(item.UserBookId, UserBookStatus.WaitForConfirmation, UserBookStatus.InProgress);
                // 買賣成立 → 雙方永久互相公開聯絡方式（複合主鍵 + ON CONFLICT 保證冪等）
                var (a, b) = ContactGrant.Order(user.Id, item.Order.BuyerId);
                await _context.Database.ExecuteSqlInterpolatedAsync(
                    $@"INSERT INTO ""ContactGrant"" (""UserAId"", ""UserBId"", ""CreatedAt"") VALUES ({a}, {b}, {DateTime.UtcNow}) ON CONFLICT DO NOTHING");
                await _notiRepo.CreateOrderAcceptedAsync(item.Order.Buyer!, item.UserBookId, item.Id);
                await _context.SaveChangesAsync();
                return (OrderItemDto?)item.ToOrderItemDtoFromOrderItem();
            });
        }

        public async Task<OrderItemDto?> CompleteSaleItemByIdAsync(AppUser user, Guid id)
        {
            // 賣家確認出貨 => 通知買家、取消這本書的排隊
            var item = await LoadOwnSaleItemAsync(user, id);
            if (item == null) return null;
            OrderStateMachine.EnsureOpen(item.Order!.OrderStatus);
            if (item.OrderItemStatus != OrderItemStatus.Accepted)
                throw new ConflictException(ErrorCodes.OrderItemInvalidStatus, "Seller should accept the order item first.");

            return await _context.RunInTransactionAsync(async () =>
            {
                await _context.TransitionOrderItemAsync(item.Id, OrderItemStatus.Accepted, OrderItemStatus.SellerSent);
                await _notiRepo.CompleteOrderItemFromSellerAsync(item.Order.Buyer!, item.UserBookId, item.Id);  // 通知買家
                await _waitRepo.RemoveWaitlistAsync(item.UserBookId);  // 通知等待這本書的使用者，取消排隊
                await _context.SaveChangesAsync();
                return (OrderItemDto?)item.ToOrderItemDtoFromOrderItem();
            });
        }

        public async Task<OrderItemDto?> GetSaleItemByIdAsync(AppUser user, Guid id)
        {
            // return 特定一筆訂購書的資訊，做為顯示用
            var item = await _context.OrderItems.AsNoTracking().Include(i => i.Order)
                .FirstOrDefaultAsync(i => i.Id == id && i.SellerId == user.Id);
            if (item == null) return null;
            var dto = item.ToOrderItemDtoFromOrderItem();
            await _context.FillContactsAsync(user.Id, [(dto, item.Order!.BuyerId)]);
            return dto;
        }

        public async Task<List<OrderItemDto>> GetSaleItemsByStatusAsync(AppUser user, OrderItemStatus? status)
        {
            // 賣家查看別人訂購自己的書訂單，status 篩選狀態；新訂單在前
            var items = _context.OrderItems.AsNoTracking().Where(oi => oi.SellerId == user.Id);
            if (status != null && Enum.IsDefined(typeof(OrderItemStatus), status))
            {
                items = items.Where(i => i.OrderItemStatus == status);
            }
            var result = await items.Include(i => i.Order)
                .OrderByDescending(i => i.Order!.CreatedAt).ThenBy(i => i.Id).ToListAsync();
            var rows = result.Select(r => (Item: r.ToOrderItemDtoFromOrderItem(), CounterpartId: r.Order!.BuyerId)).ToList();
            await _context.FillContactsAsync(user.Id, rows);
            return [.. rows.Select(r => r.Item)];
        }

        public async Task<OrderItemDto?> RejectSaleItemByIdAsync(AppUser user, Guid id)
        {
            // 更改 orderItem 狀態、userbook 狀態、發送站內通知、更新訂單狀態、遞補排隊的人
            var item = await LoadOwnSaleItemAsync(user, id);
            if (item == null) return null;
            OrderStateMachine.EnsureOpen(item.Order!.OrderStatus);
            OrderItemStateMachine.Instance.EnsureTransition(item.OrderItemStatus, OrderItemStatus.Rejected);

            return await _context.RunInTransactionAsync(async () =>
            {
                await _context.TransitionOrderItemAsync(item.Id, OrderItemStatus.Pending, OrderItemStatus.Rejected);
                await _context.TransitionUserBookAsync(item.UserBookId, UserBookStatus.WaitForConfirmation, UserBookStatus.Listed);
                await _context.RefreshOrderStatusAsync(item.OrderId);  // 全部項目都被拒絕 → 訂單 Canceled
                await _notiRepo.CreateOrderRejectedAsync(item.Order.Buyer!, item.UserBookId, item.Id);

                // 書回到架上，如果有人排隊就遞補（會加入目前的交易）
                await _waitRepo.ProcessNextInWaitlistAsync(user, item.UserBook!.AppUser!, item.UserBookId);

                await _context.SaveChangesAsync();
                return (OrderItemDto?)item.ToOrderItemDtoFromOrderItem();
            });
        }
    }
}
