using FinTrack.Application.Extensions;
using FinTrack.Infrastructure.Extensions;
using FinTrack.Infrastructure.Gamification;
using FinTrack.Infrastructure.Messaging;
using FinTrack.Worker;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton(TimeZoneInfo.FindSystemTimeZoneById(
    builder.Configuration["Recurrences:TimeZone"] ?? "America/Sao_Paulo"));
builder.Services.AddScoped<GamificationService>();
builder.Services.AddSingleton(RabbitMqConnection.Create(builder.Configuration.GetSection("RabbitMq")));
builder.Services.AddHostedService<TransactionCreatedConsumer>();

builder.Services.AddHostedService<ReportRequestedConsumer>();
builder.Services.AddHostedService<ExpiredReportsCleanup>();

await builder.Build().RunAsync();
