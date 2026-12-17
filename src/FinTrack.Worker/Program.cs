using FinTrack.Infrastructure.Market;
using FinTrack.Application.Extensions;
using FinTrack.Infrastructure.Extensions;
using FinTrack.Infrastructure.Gamification;
using FinTrack.Infrastructure.Messaging;
using FinTrack.Infrastructure.Notifications;
using FinTrack.Worker;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton(new NotificationFeatures(builder.Configuration));
builder.Services.AddScoped<NotificationRecords>();
builder.Services.AddScoped<NotificationDispatch>();
builder.Services.AddScoped<NotificationDeliveryLeases>();
builder.Services.AddSingleton<IWebPushTransport, WebPushTransport>();
builder.Services.AddHostedService<PendingPushDeliveryProcessor>();
builder.Services.AddHostedService<NotificationDispatchConsumer>();
builder.Services.AddSingleton(TimeZoneInfo.FindSystemTimeZoneById(
    builder.Configuration["Recurrences:TimeZone"] ?? "America/Sao_Paulo"));
builder.Services.AddScoped<GamificationService>();
builder.Services.AddSingleton(RabbitMqConnection.Create(builder.Configuration.GetSection("RabbitMq")));
builder.Services.AddHostedService<TransactionCreatedConsumer>();

builder.Services.AddHostedService<ReportRequestedConsumer>();
builder.Services.AddScoped<AlertNotifications>();
builder.Services.AddHostedService<AlertTriggeredConsumer>();
builder.Services.AddHostedService<ExpiredReportsCleanup>();

await builder.Build().RunAsync();
