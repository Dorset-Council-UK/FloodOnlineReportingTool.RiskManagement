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
                await ProcessBatchAsync(activity, cancellationToken);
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

    private async Task ProcessBatchAsync(Activity? activity, CancellationToken cancellationToken)
    {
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
            return;
        }

        logger.LogInformation("Processing {MessageCount} notification message(s)", pendingMessages.Count);

        foreach (var notificationMessage in pendingMessages)
        {
            await ProcessNotificationAsync(notificationMessage, scope.ServiceProvider, activity);
        }

        await riskManagementDbContext.SaveChangesAsync(cancellationToken);
    }

    private async Task ProcessNotificationAsync(GovNotifyMessage notificationMessage, IServiceProvider scopedServices, Activity? activity)
    {
        try
        {
            string templateName = GetTemplateName(notificationMessage.MessageType);
            var govNotifyClient = scopedServices.GetRequiredService<IGovNotifyClient>();

            switch (templateName)
            {
                case nameof(NewFloodReportTeamNotification):
                    await SendNewFloodReportTeamNotification(notificationMessage, govNotifyClient);
                    break;
                case nameof(NewFloodEventTeamNotification):
                    await SendNewFloodEventTeamNotification(notificationMessage, govNotifyClient);
                    break;
                case nameof(NewFloodEventYoursNotification):
                    await SendNewFloodEventYoursNotification(notificationMessage, govNotifyClient);
                    break;
                default:
                    throw new NotSupportedException($"Notification type {notificationMessage.MessageType} is not supported.");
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

    private string GetTemplateName(string messageType)
    {
        var templateName = messageType switch
        {
            nameof(NewFloodReportTeamNotification) => "NewFloodReportTeamNotification",
            nameof(NewFloodEventTeamNotification) => "NewFloodEventTeamNotification",
            nameof(NewFloodEventYoursNotification) => "NewFloodEventYoursNotification",
            _ => throw new NotSupportedException($"Notification type {messageType} is not supported."),
        };

        return templateName;
    }

    private async Task SendNewFloodReportTeamNotification(
    GovNotifyMessage notificationMessage,
    IGovNotifyClient govNotifyClient)
    {
        var message = JsonSerializer.Deserialize<NewFloodReportTeamNotification>(
            notificationMessage.Message,
            _jsonOptions)
            ?? throw new InvalidOperationException("Unable to process this notification.");

        await govNotifyClient.SendNewFloodReportTeamNotification(message);

        notificationMessage.Status = MessageStatus.Processed;
        notificationMessage.Delivered = DateTimeOffset.UtcNow;

        logger.LogInformation(
            "Sent notification message {MessageId} for new flood report",
            notificationMessage.Id);
    }

    private async Task SendNewFloodEventTeamNotification(
    GovNotifyMessage notificationMessage,
    IGovNotifyClient govNotifyClient)
    {
        var message = JsonSerializer.Deserialize<NewFloodEventTeamNotification>(
            notificationMessage.Message,
            _jsonOptions)
            ?? throw new InvalidOperationException("Unable to process this notification.");

        await govNotifyClient.SendNewFloodEventTeamNotification(message);

        notificationMessage.Status = MessageStatus.Processed;
        notificationMessage.Delivered = DateTimeOffset.UtcNow;

        logger.LogInformation(
            "Sent notification message {MessageId} for new flood event",
            notificationMessage.Id);
    }

    private async Task SendNewFloodEventYoursNotification(
    GovNotifyMessage notificationMessage,
    IGovNotifyClient govNotifyClient)
    {
        var message = JsonSerializer.Deserialize<NewFloodEventYoursNotification>(
            notificationMessage.Message,
            _jsonOptions)
            ?? throw new InvalidOperationException("Unable to process this notification.");

        await govNotifyClient.SendNewFloodEventYoursNotification(message);

        notificationMessage.Status = MessageStatus.Processed;
        notificationMessage.Delivered = DateTimeOffset.UtcNow;

        logger.LogInformation(
            "Sent notification message {MessageId} for new flood event the user created",
            notificationMessage.Id);
    }
}
