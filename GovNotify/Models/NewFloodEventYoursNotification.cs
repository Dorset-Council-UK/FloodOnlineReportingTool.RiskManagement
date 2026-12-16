namespace FloodOnlineReportingTool.GovNotify.Models;

public sealed record NewFloodEventYoursNotification
{
    public required string EmailAddress { get; init; }
    public required string DisplayName { get; init; }
    public required bool FromDevelopment { get; init; }
    public required string EventReference { get; init; }
    public required string EventUrl { get; init; }
    public string? EventTitle { get; init; }
};