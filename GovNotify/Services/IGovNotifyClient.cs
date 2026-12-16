using FloodOnlineReportingTool.GovNotify.Models;

namespace FloodOnlineReportingTool.GovNotify.Services;

public interface IGovNotifyClient
{
    /// <summary>
    /// Sends a notification email to the team when a new flood event is created</para>
    /// </summary>
    Task<string> SendNewFloodEventTeamNotification(NewFloodEventTeamNotification message);

    /// <summary>
    /// Sends a notification email to the user when a new flood event is created</para>
    /// </summary>
    Task<string> SendNewFloodEventYoursNotification(NewFloodEventYoursNotification message);

    /// <summary>
    /// Sends a notification email to the team when a new flood report is created</para>
    /// </summary>
    Task<string> SendNewFloodReportTeamNotification(NewFloodReportTeamNotification message);
}