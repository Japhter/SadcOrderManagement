using Microsoft.EntityFrameworkCore;
using Serilog;
using SadcOrderManagement.Infrastructure.Messaging;
using SadcOrderManagement.Infrastructure.Messaging.Options;
using SadcOrderManagement.Infrastructure.Persistence;
using SadcOrderManagement.Worker.Workers;

Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .CreateBootstrapLogger();

var host = Host.CreateDefaultBuilder(args)
    .UseSerilog((ctx, lc) => lc
        .ReadFrom.Configuration(ctx.Configuration)
        .Enrich.FromLogContext()
        .Enrich.WithProperty("Application", "SadcOrderManagement.Worker")
        .WriteTo.Console())
    .ConfigureServices((ctx, services) =>
    {
        services.AddDbContext<AppDbContext>(options =>
            options.UseSqlServer(
                ctx.Configuration.GetConnectionString("DefaultConnection"),
                sql => sql.EnableRetryOnFailure(maxRetryCount: 3)));

        services.Configure<RabbitMqOptions>(
            ctx.Configuration.GetSection(RabbitMqOptions.SectionName));

        services.AddSingleton<IMessagePublisher, RabbitMqPublisher>();

        services.AddHostedService<OrderCreatedConsumer>();
        services.AddHostedService<OutboxProcessor>();
    })
    .Build();

await host.RunAsync();
