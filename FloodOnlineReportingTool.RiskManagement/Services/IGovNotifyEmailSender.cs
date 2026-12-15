namespace FloodOnlineReportingTool.RiskManagement.Services;

public interface IGovNotifyEmailSender
{
    /// <summary>
    /// Sends a notification email to the team when a new flood event is created</para>
    /// </summary>
    Task<string> SendNewFloodEventTeamNotification(string emailAddress, string eventReference, string eventUrl, string eventTitle, string eventStatus);

    /// <summary>
    /// Sends a notification email to the user when a new flood event is created</para>
    /// </summary>
    Task<string> SendNewFloodEventYoursNotification(string emailAddress, string eventReference, string displayName, string eventUrl);

    /// <summary>
    /// Sends a notification email to the team when a new flood report is created</para>
    /// </summary>
    /// <returns></returns>
    Task<string> SendNewFloodReportTeamNotification(string emailAddress, string recordReference, string recordUrl);
}