using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using SadcOrderManagement.Domain.Entities;
using SadcOrderManagement.Domain.Messaging;
using SadcOrderManagement.Infrastructure.Messaging.Options;
using SadcOrderManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace SadcOrderManagement.Worker.Workers;

public class OrderCreatedConsumer : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly RabbitMqOptions _options;
    private readonly ILogger<OrderCreatedConsumer> _logger;

    private IConnection? _connection;
    private IChannel? _channel;

    private const int MaxRetries = 3;
    private const string DeadLetterExchange = "sadc.orders.dlx";
    private const string DeadLetterQueue = "sadc.orders.created.dlq";

    public OrderCreatedConsumer(
        IServiceScopeFactory scopeFactory,
        IOptions<RabbitMqOptions> options,
        ILogger<OrderCreatedConsumer> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await ConnectWithRetryAsync(stoppingToken);

        _logger.LogInformation("OrderCreatedConsumer started, listening on {Queue}", _options.OrderCreatedQueue);

        var consumer = new AsyncEventingBasicConsumer(_channel!);
        consumer.ReceivedAsync += HandleMessageAsync;

        await _channel!.BasicConsumeAsync(
            queue: _options.OrderCreatedQueue,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        await Task.Delay(Timeout.Infinite, stoppingToken).ConfigureAwait(false);
    }

    private async Task HandleMessageAsync(object sender, BasicDeliverEventArgs ea)
    {
        var body = Encoding.UTF8.GetString(ea.Body.Span);
        _logger.LogDebug("Received message: {Body}", body);

        try
        {
            var @event = JsonSerializer.Deserialize<OrderCreatedEvent>(body);
            if (@event is null)
            {
                _logger.LogWarning("Null event deserialized — nacking without requeue.");
                await _channel!.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
                return;
            }

            await ProcessOrderCreatedAsync(@event);
            await _channel!.BasicAckAsync(ea.DeliveryTag, multiple: false);
            _logger.LogInformation("Order {OrderId} processed successfully", @event.OrderId);
        }
        catch (Exception ex)
        {
            var retryCount = GetRetryCount(ea);
            _logger.LogError(ex, "Failed to process order event (attempt {Retry}/{Max})", retryCount + 1, MaxRetries);

            if (retryCount < MaxRetries)
            {
                await _channel!.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: true);
            }
            else
            {
                _logger.LogError("Max retries exceeded for message. Sending to DLQ.");
                await _channel!.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false);
            }
        }
    }

    private async Task ProcessOrderCreatedAsync(OrderCreatedEvent @event)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var order = await db.Orders.FirstOrDefaultAsync(o => o.Id == @event.OrderId);
        if (order is null)
        {
            _logger.LogWarning("Order {OrderId} not found in database", @event.OrderId);
            return;
        }

        _logger.LogInformation(
            "Simulating fulfillment for Order {OrderId} | Currency: {Currency} | Amount: {Amount}",
            @event.OrderId, @event.CurrencyCode, @event.TotalAmount);

        await Task.Delay(100);

        _logger.LogInformation("Fulfillment allocation completed for Order {OrderId}", @event.OrderId);
    }

    private static int GetRetryCount(BasicDeliverEventArgs ea)
    {
        if (ea.BasicProperties.Headers is not null &&
            ea.BasicProperties.Headers.TryGetValue("x-death", out var xDeath) &&
            xDeath is List<object> deaths && deaths.Count > 0 &&
            deaths[0] is Dictionary<string, object> death &&
            death.TryGetValue("count", out var count))
        {
            return Convert.ToInt32(count);
        }
        return 0;
    }

    private async Task ConnectWithRetryAsync(CancellationToken ct)
    {
        const int maxAttempts = 10;
        for (int attempt = 1; attempt <= maxAttempts; attempt++)
        {
            try
            {
                var factory = new ConnectionFactory
                {
                    HostName = _options.Host,
                    Port = _options.Port,
                    UserName = _options.Username,
                    Password = _options.Password,
                    VirtualHost = _options.VirtualHost,
                };

                _connection = await factory.CreateConnectionAsync(ct);
                _channel = await _connection.CreateChannelAsync(cancellationToken: ct);

                await _channel.ExchangeDeclareAsync(DeadLetterExchange, ExchangeType.Direct, durable: true, cancellationToken: ct);
                await _channel.QueueDeclareAsync(DeadLetterQueue, durable: true, exclusive: false, autoDelete: false, cancellationToken: ct);
                await _channel.QueueBindAsync(DeadLetterQueue, DeadLetterExchange, _options.OrderCreatedQueue, cancellationToken: ct);

                await _channel.ExchangeDeclareAsync(_options.Exchange, ExchangeType.Topic, durable: true, cancellationToken: ct);
                await _channel.QueueDeclareAsync(
                    queue: _options.OrderCreatedQueue,
                    durable: true,
                    exclusive: false,
                    autoDelete: false,
                    arguments: new Dictionary<string, object?>
                    {
                        ["x-dead-letter-exchange"] = DeadLetterExchange,
                    },
                    cancellationToken: ct);

                await _channel.QueueBindAsync(
                    _options.OrderCreatedQueue,
                    _options.Exchange,
                    _options.OrderCreatedRoutingKey,
                    cancellationToken: ct);

                await _channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false, cancellationToken: ct);

                _logger.LogInformation("Connected to RabbitMQ on attempt {Attempt}", attempt);
                return;
            }
            catch (Exception ex) when (attempt < maxAttempts)
            {
                _logger.LogWarning(ex, "RabbitMQ connection attempt {Attempt}/{Max} failed. Retrying in 5s...", attempt, maxAttempts);
                await Task.Delay(5000, ct);
            }
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        await base.StopAsync(cancellationToken);
        if (_channel is not null) await _channel.DisposeAsync();
        if (_connection is not null) await _connection.DisposeAsync();
    }
}
