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
                .FirstOrDefaultAsync(o => o.Id == id && o.SellerAccountIdSnapshot == seller.AccountId);

        public async Task<OrderItemDto?> AcceptSaleItemByIdAsync(AppUser user, Guid id)
        {
            // 賣家接受買家的訂單 => 更改 orderItem 狀態、userbook 狀態、發送站內通知
            var item = await LoadOwnSaleItemAsync(user, id);
            if (item == null) return null;
            OrderStateMachine.EnsureOpen(item.Order!.OrderStatus);
            OrderItemStateMachine.Instance.EnsureTransition(item.OrderItemStatus, OrderItemStatus.Accepted);

            // TODO(Phase 7B): 同一個交易內寫入 ContactGrant（買賣雙方互相公開聯絡方式），需要新的 migration。
            return await _context.RunInTransactionAsync(async () =>
            {
                await _context.TransitionOrderItemAsync(item.Id, OrderItemStatus.Pending, OrderItemStatus.Accepted);
                await _context.TransitionUserBookAsync(item.UserBookId, UserBookStatus.WaitForConfirmation, UserBookStatus.InProgress);
                await _notiRepo.CreateOrderAcceptedAsync(item.Order.Buyer!, item.UserBookId);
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
                await _notiRepo.CompleteOrderItemFromSellerAsync(item.Order.Buyer!, item.UserBookId);  // 通知買家
                await _waitRepo.RemoveWaitlistAsync(item.UserBookId);  // 通知等待這本書的使用者，取消排隊
                await _context.SaveChangesAsync();
                return (OrderItemDto?)item.ToOrderItemDtoFromOrderItem();
            });
        }

        public async Task<OrderItemDto?> GetSaleItemByIdAsync(AppUser user, Guid id)
        {
            // return 特定一筆訂購書的資訊，做為顯示用
            var item = await _context.OrderItems.Include(oi => oi.UserBook).ThenInclude(ub => ub!.AppUser).FirstOrDefaultAsync(i => i.Id == id && i.SellerAccountIdSnapshot == user.AccountId);
            if (item == null) return null;
            return item.ToOrderItemDtoFromOrderItem();
        }

        public async Task<List<OrderItemDto>?> GetSaleItemsByStatusAsync(AppUser user, OrderItemStatus? status)
        {
            // 賣家查看別人訂購自己的書訂單，status 篩選狀態
            var items = _context.OrderItems.Include(oi => oi.UserBook).ThenInclude(ub => ub!.AppUser).Where(oi => oi.SellerAccountIdSnapshot == user.AccountId).AsQueryable();
            if (status != null && Enum.IsDefined(typeof(OrderItemStatus), status))
            {
                items = items.Where(i => i.OrderItemStatus == status);
            }
            var result = await items.ToListAsync();
            return [.. result.Select(r => r.ToOrderItemDtoFromOrderItem())];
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
                await _notiRepo.CreateOrderRejectedAsync(item.Order.Buyer!, item.UserBookId);

                // 書回到架上，如果有人排隊就遞補（會加入目前的交易）
                await _waitRepo.ProcessNextInWaitlistAsync(user, item.UserBook!.AppUser!, item.UserBookId);

                await _context.SaveChangesAsync();
                return (OrderItemDto?)item.ToOrderItemDtoFromOrderItem();
            });
        }
    }
}
