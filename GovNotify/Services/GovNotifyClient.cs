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

    public async Task<string> SendNewFloodEventTeamNotification(string emailAddress, bool fromDevelopment, string eventReference, string eventUrl, string eventTitle, string eventStatus)
    {
        var templateId = _govNotifyOptions.Templates?.NewFloodEventTeam
            ?? throw new GovNotifyConfigurationException($"Missing Gov Notify template for {nameof(GovNotifyTemplates.NewFloodEventTeam)}");

        Dictionary<string, dynamic> personalisation = new(StringComparer.CurrentCulture)
        {
            { "event_reference", eventReference },
            { "from_development", fromDevelopment },
            { "event_url", eventUrl },
            { "event_title", eventTitle },
            { "event_status", eventStatus },
        };
        return await SendEmail(emailAddress, templateId, personalisation);
    }

    public Task<string> SendNewFloodEventYoursNotification(string emailAddress, bool fromDevelopment, string eventReference, string displayName, string eventUrl)
    {
        var templateId = _govNotifyOptions.Templates?.NewFloodEventYours
            ?? throw new GovNotifyConfigurationException($"Missing Gov Notify template for {nameof(GovNotifyTemplates.NewFloodEventYours)}");

        Dictionary<string, dynamic> personalisation = new(StringComparer.CurrentCulture)
        {
            { "event_reference", eventReference },
            { "from_development", fromDevelopment },
            { "display_name", displayName },
            { "event_url", eventUrl },
        };
        return SendEmail(emailAddress, templateId, personalisation);
    }

    public Task<string> SendNewFloodReportTeamNotification(NewFloodReportTeamNotification message)
    {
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






    public Task<string> SendContactDeletedNotification(string emailAddress, bool fromDevelopment, string contactType, string contactEmail, string contactDisplayName, string recordReference)
    {
        var templateId = _govNotifyOptions.Templates?.ConfirmContactDeleted
            ?? throw new GovNotifyConfigurationException($"Missing Gov Notify template for {nameof(GovNotifyTemplates.ConfirmContactDeleted)}");

        Dictionary<string, dynamic> personalisation = new(StringComparer.CurrentCulture)
        {
            { "from_development", fromDevelopment },
            { "recordReference", recordReference },
            { "contactDisplayName", contactDisplayName },
            { "contactType", contactType },
        };
        return SendEmail(emailAddress, templateId, personalisation);
    }
}