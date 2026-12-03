using backend.Enums;
using backend.Exceptions;

namespace backend.Domain.StateMachines
{
    /// <summary>
    /// 訂單（Order）狀態。訂單狀態不是獨立操作的，而是由底下所有訂單項目的狀態推導出來
    /// （<see cref="Derive"/>），每次項目狀態改變後都要重新推導並更新。
    /// <code>
    /// PendingSellerConfirm → Completed（所有項目都結束，且至少一個完成）
    /// PendingSellerConfirm → Canceled（所有項目都被拒絕）
    /// </code>
    /// Completed / Canceled 是終態。
    /// </summary>
    public sealed class OrderStateMachine : StateMachineBase<OrderStatus>
    {
        public static readonly OrderStateMachine Instance = new();

        private OrderStateMachine() : base(
            new Dictionary<OrderStatus, OrderStatus[]>
            {
                [OrderStatus.PendingSellerConfirm] = [OrderStatus.Completed, OrderStatus.Canceled],
                [OrderStatus.Completed] = [],
                [OrderStatus.Canceled] = [],
            },
            ErrorCodes.OrderInvalidStatus,
            "Order")
        {
        }

        /// <summary>
        /// 由所有訂單項目的狀態推導訂單狀態：
        /// 只要還有未結束的項目（Pending / Accepted / SellerSent）→ PendingSellerConfirm；
        /// 全部結束且至少一個 Completed → Completed；全部被拒絕 → Canceled。
        /// 沒有任何項目時維持 PendingSellerConfirm。
        /// </summary>
        public static OrderStatus Derive(IEnumerable<OrderItemStatus> itemStatuses)
        {
            var list = itemStatuses.ToList();
            if (list.Count == 0) return OrderStatus.PendingSellerConfirm;
            if (list.Any(s => !OrderItemStateMachine.IsTerminal(s))) return OrderStatus.PendingSellerConfirm;
            return list.Any(s => s == OrderItemStatus.Completed) ? OrderStatus.Completed : OrderStatus.Canceled;
        }

        /// <summary>已結束（完成或取消）的訂單不可再對其項目做任何操作。</summary>
        public static void EnsureOpen(OrderStatus status)
        {
            if (status != OrderStatus.PendingSellerConfirm)
                throw new ConflictException(ErrorCodes.OrderInvalidStatus, $"Order is already {status}.");
        }
    }
}
