namespace FloodOnlineReportingTool.RiskManagement.Options;

internal class GovNotifyTemplates
{
    /// <summary>
    ///     <para>GovNotify template Id under New FORT > Risk Management > New Flood Event (Team)</para>
    ///     <para>This template is used to notify the team when a new flood event is created</para>
    /// </summary>
    public required string NewFloodEventTeam { get; init; }

    /// <summary>
    ///     <para>GovNotify template Id under New FORT > Risk Management > New Flood Event (Yours)</para>
    ///     <para>This template is used to notify the user when a new flood event is created</para>
    /// </summary>
    public required string NewFloodEventYours { get; init; }

    /// <summary>
    ///     <para>GovNotify template Id under New FORT > Risk Management > New Flood Report (Team)</para>
    ///     <para>This template is used to notify the team when a new flood report is created</para>
    /// </summary>
    public required string NewFloodReportTeam { get; init; }
}