using backend.Domain.StateMachines;
using backend.Enums;
using backend.Exceptions;

namespace backend.Tests.Domain;

public class OrderStatusDerivationTests
{
    private static OrderStatus Derive(params OrderItemStatus[] s) => OrderStateMachine.Derive(s);

    [Fact]
    public void No_items_stays_pending() => Assert.Equal(OrderStatus.PendingSellerConfirm, Derive());

    [Theory]
    [InlineData(OrderItemStatus.Pending)]
    [InlineData(OrderItemStatus.Accepted)]
    [InlineData(OrderItemStatus.SellerSent)]
    public void Any_unfinished_item_keeps_order_pending(OrderItemStatus unfinished)
    {
        Assert.Equal(OrderStatus.PendingSellerConfirm, Derive(unfinished));
        Assert.Equal(OrderStatus.PendingSellerConfirm, Derive(OrderItemStatus.Completed, unfinished));
        Assert.Equal(OrderStatus.PendingSellerConfirm, Derive(OrderItemStatus.Rejected, unfinished));
    }

    [Fact]
    public void All_completed_is_completed() =>
        Assert.Equal(OrderStatus.Completed, Derive(OrderItemStatus.Completed, OrderItemStatus.Completed));

    [Fact]
    public void All_rejected_is_canceled() =>
        Assert.Equal(OrderStatus.Canceled, Derive(OrderItemStatus.Rejected, OrderItemStatus.Rejected));

    [Fact]
    public void Mixed_completed_and_rejected_is_completed() =>
        Assert.Equal(OrderStatus.Completed, Derive(OrderItemStatus.Rejected, OrderItemStatus.Completed));

    [Theory]
    [InlineData(OrderStatus.Completed)]
    [InlineData(OrderStatus.Canceled)]
    public void Finished_orders_reject_further_operations(OrderStatus status)
    {
        var ex = Assert.Throws<ConflictException>(() => OrderStateMachine.EnsureOpen(status));
        Assert.Equal(ErrorCodes.OrderInvalidStatus, ex.Code);
    }

    [Fact]
    public void Pending_order_is_open() => OrderStateMachine.EnsureOpen(OrderStatus.PendingSellerConfirm);
}
