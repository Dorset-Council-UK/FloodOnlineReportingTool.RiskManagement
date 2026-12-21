using FloodOnlineReportingTool.Contracts;
using FloodOnlineReportingTool.Contracts.Shared;
using FloodOnlineReportingTool.Database.Models.ResultModels;

namespace FloodOnlineReportingTool.Database.Repositories;

public interface IFloodReportRepository
{
    Task<Result<FloodReportStatusUpdateRequested>> TriggerInvestigation(string reference, Guid? currentRecordStatusID, Customer customer, CancellationToken cancellationToken);
}
