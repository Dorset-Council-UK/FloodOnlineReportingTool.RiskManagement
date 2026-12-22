using FloodOnlineReportingTool.Contracts.Shared;

namespace Messaging.Options;

public class RiskManagementOptions
{
    public const string SectionName = "RiskManagement";

    public required Customer Customer { get; init; }
}
