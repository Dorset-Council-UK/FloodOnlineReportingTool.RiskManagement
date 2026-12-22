using Azure.Messaging.ServiceBus;
using FloodOnlineReportingTool.Database.DbContexts;
using FloodOnlineReportingTool.Database.Repositories;
using Messaging;
using Messaging.Consumers;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Azure;

var builder = Host.CreateApplicationBuilder(args);

builder.AddKeyVaults();
builder.AddMessagingOptions();
builder.AddRiskManagerOptions();

builder.Services.AddMemoryCache();
builder.Services
    .AddScoped<IActionLogRepository, ActionLogRepository>()
    .AddScoped<ICommonRepository, CommonRepository>();

// Consumers
builder.Services
    .AddSingleton<IInboxConsumer, FloodReportCreatedConsumer>();

builder.AddGovNotify();

builder.Services.AddHostedService<OutboxWorker>();
builder.Services.AddHostedService<NotifyWorker>();
builder.Services.AddHostedService<InboxWorker>();

// add database
string? databaseConnectionString = builder.Configuration.GetConnectionString("FloodReportingRiskManagement");
if (string.IsNullOrWhiteSpace(databaseConnectionString))
{
    throw new InvalidOperationException("Missing configuration setting: The database connection string 'FloodReportingRiskManagement' is missing.");
}
builder.Services.AddDbContextFactory<RiskManagementDbContext>(options => 
    options.UseNpgsql(databaseConnectionString, npgsqlOptions => npgsqlOptions.UseNetTopologySuite()));

// add service bus
string? serviceBusConnectionString = builder.Configuration.GetConnectionString("service-bus");
if (string.IsNullOrWhiteSpace(serviceBusConnectionString))
{
    throw new InvalidOperationException("Missing configuration setting: The service bus connection string 'service-bus' is missing.");
}
builder.Services.AddAzureClients(clientBuilder =>
{
    clientBuilder
        .AddServiceBusClient(serviceBusConnectionString)
        .ConfigureOptions(options =>
        {
            options.TransportType = ServiceBusTransportType.AmqpWebSockets;
        });
});

await builder.Build().RunAsync();