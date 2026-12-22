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

    public async Task<Result<FloodReportStatusUpdateRequested>> TriggerInvestigation(string reference, Guid? currentRecordStatusID, Customer customer, CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);

        var outMessage = new FloodReportStatusUpdateRequested(reference,
            currentRecordStatusID ?? RecordStatusIds.Error,
            RecordStatusIds.ActionNeeded,
            DateTimeOffset.UtcNow,
            string.Empty,
            customer);
        OutboxMessage outboxMessage = new()
        {
            MessageType = nameof(FloodReportStatusUpdateRequested),
            Message = JsonSerializer.Serialize(outMessage, _jsonOptions),
            Status = MessageStatus.Pending,
        };
        context.OutboxMessages.Add(outboxMessage);
        await context.SaveChangesAsync(cancellationToken);

        return Result<FloodReportStatusUpdateRequested>.Success(outMessage);
    }
}
