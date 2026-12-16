using FloodOnlineReportingTool.Contracts;
using FloodOnlineReportingTool.Contracts.Topics;
using FloodOnlineReportingTool.Database.DbContexts;
using FloodOnlineReportingTool.Database.Models.Messaging;
using FloodOnlineReportingTool.GovNotify.Models;
using FloodOnlineReportingTool.GovNotify.Services;
using Microsoft.EntityFrameworkCore;
using System.Diagnostics;
using System.Text.Json;

namespace Messaging;

public sealed class NotifyWorker(
    ILogger<NotifyWorker> logger,
    IServiceProvider serviceProvider,
    IHostEnvironment hostEnvironment
) : BackgroundService
{
    public const string ActivitySourceName = "NotifyWorker";
    private static readonly ActivitySource _activitySource = new(ActivitySourceName);
    private const int BatchSize = 10;
    private readonly JsonSerializerOptions _jsonOptions = JsonSerializerOptions.Web;

    private const string _source = "FloodOnlineReportingTool.RiskManagement";
    private readonly string _environment = hostEnvironment.EnvironmentName;
    private static readonly string _machineName = Environment.MachineName;

    protected override async Task ExecuteAsync(CancellationToken cancellationToken)
    {
        logger.LogInformation("Notify worker has started...");

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(10));

        while (await timer.WaitForNextTickAsync(cancellationToken))
        {
            using var activity = _activitySource.StartActivity("Processing notification messages", ActivityKind.Producer);
            logger.LogDebug("Checking for pending notification messages");

            try
            {
                // get the pending notification messages
                await using var scope = serviceProvider.CreateAsyncScope();
                var riskManagementDbContext = scope.ServiceProvider.GetRequiredService<RiskManagementDbContext>();
                List<GovNotifyMessage> pendingMessages = await riskManagementDbContext.GovNotifyMessages
                    .Where(m => m.Status == MessageStatus.Pending)
                    .OrderByDescending(m => m.Priority)
                    .ThenBy(m => m.Created) // FIFO processing
                    .Take(BatchSize)
                    .ToListAsync(cancellationToken);

                if (pendingMessages.Count == 0)
                {
                    logger.LogDebug("No pending notification messages");
                    continue;
                }

                logger.LogInformation("Processing {MessageCount} notification message(s)", pendingMessages.Count);

                foreach (var notificationMessage in pendingMessages)
                {
                    try
                    {
                        string templateName = GetTemplateName(notificationMessage.MessageType);

                        if (string.Equals(templateName, GetTemplateName(nameof(NewFloodReportTeamNotification)), StringComparison.OrdinalIgnoreCase))
                        {

                            var message = JsonSerializer.Deserialize<NewFloodReportTeamNotification>(notificationMessage.Message, _jsonOptions);

                            if (message == null)
                            {
                                throw new InvalidOperationException("Unable to process this notification.");
                            }

                            var govNotifyClient = scope.ServiceProvider.GetRequiredService<IGovNotifyClient>();
                            var result = await govNotifyClient.SendNewFloodReportTeamNotification(
                                message
                                );

                            notificationMessage.Status = MessageStatus.Processed;
                            notificationMessage.Delivered = DateTimeOffset.UtcNow;

                            logger.LogInformation("Sent notification message {MessageId} to notification template {TemplateName}", notificationMessage.Id, notificationMessage.MessageType);
                        }
                        
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        notificationMessage.Status = MessageStatus.Failed;
                        notificationMessage.ErrorReason = ex.Message;

                        activity?.AddException(ex);
                        logger.LogError(ex, "Failed to send notification message {MessageId}", notificationMessage.Id);
                    }
                }

                await riskManagementDbContext.SaveChangesAsync(cancellationToken);
            }
            catch (OperationCanceledException)
            {
                // Cancellation requested — exit gracefully
                break;
            }
            catch (Exception ex)
            {
                activity?.AddException(ex);
                logger.LogError(ex, "Error processing notification messages");
            }
        }

        logger.LogInformation("Notification worker stopping...");
    }

    private string GetTemplateName(string messageType)
    {
        var templateName = messageType switch
        {
            nameof(NewFloodReportTeamNotification) => "NewFloodReportTeamNotification",
            _ => throw new NotSupportedException($"Notification type {messageType} is not supported."),
        };

        return templateName;
    }
}
