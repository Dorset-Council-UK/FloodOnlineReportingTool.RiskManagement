using FloodOnlineReportingTool.GovNotify.Exceptions;
using FloodOnlineReportingTool.GovNotify.Models;
using FloodOnlineReportingTool.GovNotify.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Notify.Client;

namespace FloodOnlineReportingTool.GovNotify.Services;

public sealed class GovNotifyClient(
    ILogger<GovNotifyClient> logger,
    IOptions<GovNotifyOptions> options,
    NotificationClient notificationClient
) : IGovNotifyClient
{
    private readonly GovNotifyOptions _govNotifyOptions = options.Value;

    /// <summary>
    ///     <para>Send an email to the specified email address via GovNotify.</para>
    ///     <para>If there is a problem pass the exception back up.</para>
    /// </summary>
    /// <remarks>
    /// Error codes are documented at <see href="https://docs.notifications.service.gov.uk/net.html#send-an-email-error-codes">Error Codes</see>
    /// </remarks>
    private async Task<string> SendEmail(string emailAddress, string templateId, Dictionary<string, dynamic>? personalisation, string? clientReference = null, string? emailReplyToId = null, string? oneClickUnsubscribeURL = null)
    {
        var response = await notificationClient
            .SendEmailAsync(emailAddress, templateId, personalisation, clientReference, emailReplyToId, oneClickUnsubscribeURL);

        logger.LogInformation("Email sent with GovNotify response ID {ResponseId}", response.id);

        return response.id;
    }

    public async Task<string> SendNewFloodEventTeamNotification(NewFloodEventTeamNotification message)
    {
        // This notification is to tell responsible teams that a new flood event has been created.
        // It is sent to the team email address.
        var templateId = _govNotifyOptions.Templates?.NewFloodEventTeam
            ?? throw new GovNotifyConfigurationException($"Missing Gov Notify template for {nameof(GovNotifyTemplates.NewFloodEventTeam)}");

        Dictionary<string, dynamic> personalisation = new(StringComparer.CurrentCulture)
        {
            { "event_reference", message.EventReference },
            { "from_development", message.FromDevelopment },
            { "event_url", message.EventUrl },
            { "event_title", message.EventTitle },
            { "event_status", message.EventStatus },
        };
        return await SendEmail(message.EmailAddress, templateId, personalisation);
    }

    public Task<string> SendNewFloodEventYoursNotification(NewFloodEventYoursNotification message)
    {
        // This notification is for the user that created the flood event. 
        var templateId = _govNotifyOptions.Templates?.NewFloodEventYours
            ?? throw new GovNotifyConfigurationException($"Missing Gov Notify template for {nameof(GovNotifyTemplates.NewFloodEventYours)}");

        Dictionary<string, dynamic> personalisation = new(StringComparer.CurrentCulture)
        {
            { "from_development", message.FromDevelopment },
            { "event_reference", message.EventReference },
            { "display_name", message.DisplayName },
            { "event_title", message.EventTitle },
            { "event_url", message.EventUrl.AbsoluteUri },
        };
        return SendEmail(message.EmailAddress, templateId, personalisation);
    }

    public Task<string> SendNewFloodReportTeamNotification(NewFloodReportTeamNotification message)
    {
        // This notification is to tell responsible teams that a new flood report has been created.
        // It is sent to the team email address.
        var templateId = _govNotifyOptions.Templates?.NewFloodReportTeam
            ?? throw new GovNotifyConfigurationException($"Missing Gov Notify template for {nameof(GovNotifyTemplates.NewFloodReportTeam)}");

        Dictionary<string, dynamic> personalisation = new(StringComparer.CurrentCulture)
        {
            { "record_reference", message.RecordReference },
            { "from_development", message.FromDevelopment },
            { "record_url", message.RecordUrl },
        };
        return SendEmail(message.EmailAddress, templateId, personalisation);
    }
}