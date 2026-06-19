namespace SadcOrderManagement.Infrastructure.Messaging.Options;

public class RabbitMqOptions
{
    public const string SectionName = "RabbitMQ";

    public string Host { get; set; } = "localhost";
    public int Port { get; set; } = 5672;
    public string Username { get; set; } = "guest";
    public string Password { get; set; } = "guest";
    public string VirtualHost { get; set; } = "/";
    public string Exchange { get; set; } = "sadc.orders";
    public string OrderCreatedQueue { get; set; } = "sadc.orders.created";
    public string OrderCreatedRoutingKey { get; set; } = "order.created";
}
