using FloodOnlineReportingTool.Contracts;
using FloodOnlineReportingTool.Database.Models.ResultModels;

namespace FloodOnlineReportingTool.Database.Repositories;

public interface IFloodReportRepository
{
    Task<Result<FloodReportStatusUpdateRequested>> TriggerInvestigation(string reference, Guid? currentRecordStatusID, CancellationToken cancellationToken);
}
