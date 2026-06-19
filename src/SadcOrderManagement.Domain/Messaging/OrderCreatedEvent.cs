namespace SadcOrderManagement.Domain.Messaging;

public record OrderCreatedEvent(
    Guid OrderId,
    Guid CustomerId,
    string CurrencyCode,
    decimal TotalAmount,
    DateTime CreatedAt
);
