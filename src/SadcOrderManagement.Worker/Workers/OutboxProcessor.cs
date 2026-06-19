using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SadcOrderManagement.Infrastructure.Messaging;
using SadcOrderManagement.Infrastructure.Messaging.Options;
using SadcOrderManagement.Infrastructure.Persistence;

namespace SadcOrderManagement.Worker.Workers;

public class OutboxProcessor : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IMessagePublisher _publisher;
    private readonly RabbitMqOptions _options;
    private readonly ILogger<OutboxProcessor> _logger;

    private static readonly TimeSpan _pollInterval = TimeSpan.FromSeconds(10);
    private const int MaxRetries = 5;

    public OutboxProcessor(
        IServiceScopeFactory scopeFactory,
        IMessagePublisher publisher,
        IOptions<RabbitMqOptions> options,
        ILogger<OutboxProcessor> logger)
    {
        _scopeFactory = scopeFactory;
        _publisher = publisher;
        _options = options.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("OutboxProcessor started with {Interval}s poll interval", _pollInterval.TotalSeconds);

        while (!stoppingToken.IsCancellationRequested)
        {
            await ProcessBatchAsync(stoppingToken);
            await Task.Delay(_pollInterval, stoppingToken);
        }
    }

    private async Task ProcessBatchAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var pending = await db.OutboxMessages
            .Where(m => m.ProcessedAt == null && m.RetryCount < MaxRetries)
            .OrderBy(m => m.CreatedAt)
            .Take(50)
            .ToListAsync(ct);

        if (pending.Count == 0) return;

        _logger.LogDebug("Processing {Count} outbox messages", pending.Count);

        foreach (var message in pending)
        {
            try
            {
                await _publisher.PublishAsync(
                    _options.Exchange,
                    _options.OrderCreatedRoutingKey,
                    message.Payload,
                    ct);

                message.ProcessedAt = DateTime.UtcNow;
                _logger.LogInformation("Outbox message {Id} ({EventType}) published", message.Id, message.EventType);
            }
            catch (Exception ex)
            {
                message.RetryCount++;
                message.Error = ex.Message;
                _logger.LogError(ex, "Outbox message {Id} failed (attempt {Retry})", message.Id, message.RetryCount);
            }
        }

        await db.SaveChangesAsync(ct);
    }
}
