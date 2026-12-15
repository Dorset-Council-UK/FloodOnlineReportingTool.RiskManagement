using FloodOnlineReportingTool.GovNotify.Models;

namespace FloodOnlineReportingTool.GovNotify.Services;

public interface IGovNotifyClient
{
    /// <summary>
    /// Sends a notification email to the team when a new flood event is created</para>
    /// </summary>
    Task<string> SendNewFloodEventTeamNotification(string emailAddress, bool fromDevelopment, string eventReference, string eventUrl, string eventTitle, string eventStatus);

    /// <summary>
    /// Sends a notification email to the user when a new flood event is created</para>
    /// </summary>
    Task<string> SendNewFloodEventYoursNotification(string emailAddress, bool fromDevelopment, string eventReference, string displayName, string eventUrl);

    /// <summary>
    /// Sends a notification email to the team when a new flood report is created</para>
    /// </summary>
    Task<string> SendNewFloodReportTeamNotification(NewFloodReportTeamNotification message);





    // Contact notifications
    Task<string> SendContactDeletedNotification(string emailAddress, bool fromDevelopment, string contactType, string contactEmail, string contactDisplayName, string recordReference);
}