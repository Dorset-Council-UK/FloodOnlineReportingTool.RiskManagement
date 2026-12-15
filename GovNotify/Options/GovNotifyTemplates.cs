namespace FloodOnlineReportingTool.GovNotify.Options;

public sealed class GovNotifyTemplates
{
    /// <summary>
    ///     <para>GovNotify template Id under New FORT > Risk Management > New Flood Event (Team)</para>
    ///     <para>This template is used to notify the team when a new flood event is created</para>
    /// </summary>
    public string? NewFloodEventTeam { get; init; }

    /// <summary>
    ///     <para>GovNotify template Id under New FORT > Risk Management > New Flood Event (Yours)</para>
    ///     <para>This template is used to notify the user when a new flood event is created</para>
    /// </summary>
    public string? NewFloodEventYours { get; init; }

    /// <summary>
    ///     <para>GovNotify template Id under New FORT > Risk Management > New Flood Report (Team)</para>
    ///     <para>This template is used to notify the team when a new flood report is created</para>
    /// </summary>
    public string? NewFloodReportTeam { get; init; }





    /// <summary>
    ///     <para>GovNotify template Id under ? > ?. Name: ?.</para>
    ///     <para>This template is used to let the contact know that their details have been removed.</para>
    /// </summary>
    public string? ConfirmContactDeleted { get; init; }
}