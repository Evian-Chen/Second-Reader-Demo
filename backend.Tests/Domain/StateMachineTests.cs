using backend.Domain.StateMachines;
using backend.Enums;
using backend.Exceptions;

namespace backend.Tests.Domain;

public class StateMachineTests
{
    /// <summary>窮舉所有 (from, to) 組合：只有表上列出的（及同狀態 no-op）是合法的。</summary>
    private static void AssertExactly<T>(StateMachineBase<T> machine, Dictionary<T, T[]> legal) where T : struct, Enum
    {
        foreach (var from in Enum.GetValues<T>())
        foreach (var to in Enum.GetValues<T>())
        {
            var expected = EqualityComparer<T>.Default.Equals(from, to)
                || (legal.TryGetValue(from, out var targets) && targets.Contains(to));
            Assert.True(machine.CanTransition(from, to) == expected, $"{typeof(T).Name}: {from} -> {to} expected {expected}");
        }
    }

    [Fact]
    public void UserBook_transitions_are_exactly_the_documented_ones()
    {
        AssertExactly(UserBookStateMachine.Instance, new()
        {
            [UserBookStatus.Drafted] = [UserBookStatus.Listed, UserBookStatus.Delisted],
            [UserBookStatus.Listed] = [UserBookStatus.Drafted, UserBookStatus.Delisted, UserBookStatus.Reserved],
            [UserBookStatus.Delisted] = [UserBookStatus.Drafted, UserBookStatus.Listed],
            [UserBookStatus.Reserved] = [UserBookStatus.Listed, UserBookStatus.WaitForConfirmation],
            [UserBookStatus.WaitForConfirmation] = [UserBookStatus.Listed, UserBookStatus.InProgress],
            [UserBookStatus.InProgress] = [UserBookStatus.Completed],
        });
    }

    [Fact]
    public void OrderItem_transitions_are_exactly_the_documented_ones()
    {
        AssertExactly(OrderItemStateMachine.Instance, new()
        {
            [OrderItemStatus.Pending] = [OrderItemStatus.Accepted, OrderItemStatus.Rejected],
            [OrderItemStatus.Accepted] = [OrderItemStatus.SellerSent],
            [OrderItemStatus.SellerSent] = [OrderItemStatus.Completed],
        });
    }

    [Fact]
    public void Order_transitions_are_exactly_the_documented_ones()
    {
        AssertExactly(OrderStateMachine.Instance, new()
        {
            [OrderStatus.PendingSellerConfirm] = [OrderStatus.Completed, OrderStatus.Canceled],
        });
    }

    [Fact]
    public void Waitlist_transitions_are_exactly_the_documented_ones()
    {
        AssertExactly(WaitlistStateMachine.Instance, new()
        {
            [WaitlistStatus.Waiting] = [WaitlistStatus.Accepted, WaitlistStatus.Canceled],
            [WaitlistStatus.Accepted] = [WaitlistStatus.Canceled, WaitlistStatus.Waiting],
            [WaitlistStatus.Canceled] = [WaitlistStatus.Waiting],
        });
    }

    [Fact]
    public void Illegal_transition_throws_409_with_stable_code()
    {
        var ex = Assert.Throws<ConflictException>(() =>
            UserBookStateMachine.Instance.EnsureTransition(UserBookStatus.Completed, UserBookStatus.Listed));
        Assert.Equal(409, ex.StatusCode);
        Assert.Equal(ErrorCodes.BookStatusTransitionNotAllowed, ex.Code);

        Assert.Equal(ErrorCodes.OrderItemInvalidStatus,
            Assert.Throws<ConflictException>(() => OrderItemStateMachine.Instance.EnsureTransition(OrderItemStatus.Pending, OrderItemStatus.Completed)).Code);
        Assert.Equal(ErrorCodes.WaitlistInvalidStatus,
            Assert.Throws<ConflictException>(() => WaitlistStateMachine.Instance.EnsureTransition(WaitlistStatus.Rejected, WaitlistStatus.Waiting)).Code);
    }

    [Fact]
    public void Legal_transition_does_not_throw()
    {
        UserBookStateMachine.Instance.EnsureTransition(UserBookStatus.Listed, UserBookStatus.Reserved);
        OrderItemStateMachine.Instance.EnsureTransition(OrderItemStatus.Accepted, OrderItemStatus.SellerSent);
    }

    [Theory]
    [InlineData(UserBookStatus.Drafted, true)]
    [InlineData(UserBookStatus.Listed, true)]
    [InlineData(UserBookStatus.Delisted, true)]
    [InlineData(UserBookStatus.Reserved, false)]
    [InlineData(UserBookStatus.WaitForConfirmation, false)]
    [InlineData(UserBookStatus.InProgress, false)]
    [InlineData(UserBookStatus.Completed, false)]
    public void Only_draft_listed_delisted_are_seller_controlled(UserBookStatus status, bool expected) =>
        Assert.Equal(expected, UserBookStateMachine.IsSellerControlled(status));
}
