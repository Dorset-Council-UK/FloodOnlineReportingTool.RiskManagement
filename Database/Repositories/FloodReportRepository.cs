using FloodOnlineReportingTool.Contracts;
using FloodOnlineReportingTool.Contracts.Shared;
using FloodOnlineReportingTool.Database.DbContexts;
using FloodOnlineReportingTool.Database.Models.Messaging;
using FloodOnlineReportingTool.Database.Models.ResultModels;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace FloodOnlineReportingTool.Database.Repositories;

public class FloodReportRepository(
    IDbContextFactory<RiskManagementDbContext> contextFactory
) : IFloodReportRepository
{
    private readonly JsonSerializerOptions _jsonOptions = JsonSerializerOptions.Web;

    public async Task<Result<FloodReportSourceStatusUpdateRequested>> TriggerInvestigation(string reference, Guid? currentRecordStatusID, CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);

        var outMessage = new FloodReportSourceStatusUpdateRequested(reference,
            string.Empty,
            currentRecordStatusID ?? RecordStatusIds.Error,
            RecordStatusIds.ActionNeeded,
            DateTimeOffset.UtcNow);
        OutboxMessage outboxMessage = new()
        {
            MessageType = nameof(FloodReportSourceStatusUpdateRequested),
            Message = JsonSerializer.Serialize(outMessage, _jsonOptions),
            Status = MessageStatus.Pending,
        };
        context.OutboxMessages.Add(outboxMessage);
        await context.SaveChangesAsync(cancellationToken);

        return Result<FloodReportSourceStatusUpdateRequested>.Success(outMessage);
    }
}
