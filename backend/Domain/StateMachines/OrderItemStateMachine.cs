using backend.Enums;
using backend.Exceptions;

namespace backend.Domain.StateMachines
{
    /// <summary>
    /// 訂單項目（OrderItem）的狀態轉換。
    /// <code>
    /// Pending → Accepted（賣家接受）→ SellerSent（賣家出貨）→ Completed（買家確認收貨）
    /// Pending → Rejected（賣家拒絕）
    /// </code>
    /// Rejected / Completed 是終態。
    /// </summary>
    public sealed class OrderItemStateMachine : StateMachineBase<OrderItemStatus>
    {
        public static readonly OrderItemStateMachine Instance = new();

        private OrderItemStateMachine() : base(
            new Dictionary<OrderItemStatus, OrderItemStatus[]>
            {
                [OrderItemStatus.Pending] = [OrderItemStatus.Accepted, OrderItemStatus.Rejected],
                [OrderItemStatus.Accepted] = [OrderItemStatus.SellerSent],
                [OrderItemStatus.SellerSent] = [OrderItemStatus.Completed],
                [OrderItemStatus.Rejected] = [],
                [OrderItemStatus.Completed] = [],
            },
            ErrorCodes.OrderItemInvalidStatus,
            "Order item")
        {
        }

        public static bool IsTerminal(OrderItemStatus status) =>
            status is OrderItemStatus.Rejected or OrderItemStatus.Completed;
    }
}
