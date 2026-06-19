namespace SadcOrderManagement.Domain.Common;

using SadcOrderManagement.Domain.Entities;

public static class OrderStateMachine
{
    private static readonly Dictionary<OrderStatus, HashSet<OrderStatus>> _transitions = new()
    {
        [OrderStatus.Pending]   = new HashSet<OrderStatus> { OrderStatus.Paid, OrderStatus.Cancelled },
        [OrderStatus.Paid]      = new HashSet<OrderStatus> { OrderStatus.Fulfilled, OrderStatus.Cancelled },
        [OrderStatus.Fulfilled] = new HashSet<OrderStatus>(),
        [OrderStatus.Cancelled] = new HashSet<OrderStatus>(),
    };

    public static bool CanTransition(OrderStatus from, OrderStatus to) =>
        _transitions.TryGetValue(from, out var allowed) && allowed.Contains(to);

    public static IEnumerable<OrderStatus> AllowedTransitions(OrderStatus from) =>
        _transitions.TryGetValue(from, out var allowed) ? allowed : Enumerable.Empty<OrderStatus>();
}
