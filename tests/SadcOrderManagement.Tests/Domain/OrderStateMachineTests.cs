using FluentAssertions;
using SadcOrderManagement.Domain.Common;
using SadcOrderManagement.Domain.Entities;
using Xunit;

namespace SadcOrderManagement.Tests.Domain;

public class OrderStateMachineTests
{
    [Theory]
    [InlineData(OrderStatus.Pending,   OrderStatus.Paid,      true)]
    [InlineData(OrderStatus.Pending,   OrderStatus.Cancelled, true)]
    [InlineData(OrderStatus.Pending,   OrderStatus.Fulfilled, false)]
    [InlineData(OrderStatus.Paid,      OrderStatus.Fulfilled, true)]
    [InlineData(OrderStatus.Paid,      OrderStatus.Cancelled, true)]
    [InlineData(OrderStatus.Paid,      OrderStatus.Pending,   false)]
    [InlineData(OrderStatus.Fulfilled, OrderStatus.Cancelled, false)]
    [InlineData(OrderStatus.Fulfilled, OrderStatus.Paid,      false)]
    [InlineData(OrderStatus.Cancelled, OrderStatus.Pending,   false)]
    [InlineData(OrderStatus.Cancelled, OrderStatus.Paid,      false)]
    public void CanTransition_ReturnsExpected(OrderStatus from, OrderStatus to, bool expected)
    {
        OrderStateMachine.CanTransition(from, to).Should().Be(expected);
    }

    [Fact]
    public void AllowedTransitions_FromFulfilled_ReturnsEmpty()
    {
        OrderStateMachine.AllowedTransitions(OrderStatus.Fulfilled).Should().BeEmpty();
    }

    [Fact]
    public void AllowedTransitions_FromPending_ContainsPaidAndCancelled()
    {
        var allowed = OrderStateMachine.AllowedTransitions(OrderStatus.Pending);
        allowed.Should().Contain(OrderStatus.Paid);
        allowed.Should().Contain(OrderStatus.Cancelled);
        allowed.Should().NotContain(OrderStatus.Fulfilled);
    }
}
