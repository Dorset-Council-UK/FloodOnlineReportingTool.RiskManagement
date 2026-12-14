namespace FloodOnlineReportingTool.RiskManagement.Options;

internal class GovNotifyOptions
{
    public const string SectionName = "GovNotify";

    public required string ApiKey { get; init; }
    public required GovNotifyTemplates Templates { get; init; }
    public string? TestEmail { get; init; }
}