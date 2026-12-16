using FloodOnlineReportingTool.Contracts;
using FloodOnlineReportingTool.Contracts.Shared.Search;
using FloodOnlineReportingTool.Database.DbContexts;
using FloodOnlineReportingTool.Database.Models.Actions;
using FloodOnlineReportingTool.Database.Models.Messaging;
using FloodOnlineReportingTool.Database.Models.ResultModels;
using FloodOnlineReportingTool.GovNotify.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using NetTopologySuite.Geometries;
using System.Text.Json;

namespace FloodOnlineReportingTool.Database.Repositories;

public class ActionLogRepository(
    IDbContextFactory<RiskManagementDbContext> contextFactory,
    ICommonRepository commonRepository,
    IHostEnvironment environment
) : IActionLogRepository
{
    private readonly JsonSerializerOptions _jsonOptions = JsonSerializerOptions.Web;

    public async Task<Result<ActionLog>> CreateActionLog(FloodReportCreated incomingAction, string recordUrl, CancellationToken ct)
    {
        await using var context = await contextFactory.CreateDbContextAsync(ct);

        // Look up the 'ReportNew' action definition seeded into the database
        var actionDefinition = await context.ActionDefinitions
            .FirstOrDefaultAsync(a => a.Name == "ReportNew", ct);

        if (actionDefinition == null)
        {
            return Result<ActionLog>.Failure(["Action definition 'ReportNew' not found"]);
        }

        var newAction = new ActionLog
        {
            ReportReference = incomingAction.Reference,
            PointGeom = new Point(incomingAction.Easting, incomingAction.Northing),
            ActionId = actionDefinition.Id,
            Action = actionDefinition,
        };
        context.ActionLogs.Add(newAction);

        var allEmails = await commonRepository.GetAllEmails(ct);
        foreach (var emailTeam in allEmails)
        {
            NewFloodReportTeamNotification message = new()
            {
                FromDevelopment = environment.IsDevelopment(),
                EmailAddress = emailTeam.Email,
                RecordReference = incomingAction.Reference,
                RecordUrl = recordUrl,
            };
            GovNotifyMessage govNotifyMessage = new()
            {
                MessageType = nameof(NewFloodReportTeamNotification),
                Message = JsonSerializer.Serialize(message, _jsonOptions),
                Status = MessageStatus.Pending,
            };

            context.GovNotifyMessages.Add(govNotifyMessage);
        }

        await context.SaveChangesAsync(ct);

        return Result<ActionLog>.Success(newAction);
    }

    // TODO: Add filter by user functions. This should include filtering by:
    // - Organisation of the user
    // - User range assigned to the user
    // - The users permission level (e.g. only show actions that the user has permissions to fulfil)
    /// <summary>
    /// Counts are filtered for actions that need an action to be completed. 
    /// </summary>
    public async Task<int> GetActionCountForUser(CancellationToken ct)
    {
        await using var context = await contextFactory.CreateDbContextAsync(ct);

        // TODO insert user filter and cache it per user to avoid multiple queries for the same user

        return await context.ActionLogs.Where(a => a.ActionedAt == null).CountAsync(ct);
    }

    /// <summary>
    /// Counts are filtered for actions that need an action to be completed and within the last 30 days. 
    /// </summary>
    public async Task<int> GetPropertyCountForUser(CancellationToken ct)
    {
        await using var context = await contextFactory.CreateDbContextAsync(ct);

        // TODO insert user filter and cache it per user to avoid multiple queries for the same user
        var thirtyDaysAgo = DateTimeOffset.UtcNow.AddDays(-30);
        return await context.ActionLogs
            .Where(a => a.Action.Name == "ReportNew")
            .Where(a => a.LoggedAt >= thirtyDaysAgo && a.LoggedAt <= DateTimeOffset.UtcNow)
            .Where(a => a.ActionedAt == null)
            .CountAsync(ct);

    }

    public async Task<IReadOnlyCollection<ActionLog>> GetActionLogsForUser(CancellationToken ct)
    {
        await using var context = await contextFactory.CreateDbContextAsync(ct);

        // TODO insert user filter and cache it per user to avoid multiple queries for the same user

        var actionLogs = await context.ActionLogs
            .Include(al => al.Action)
            .OrderByDescending(a => a.Action.Name)
            .ToListAsync(ct);
        return actionLogs;
    }

    public async Task<PagedResult<ActionLog>> GetPagedActionLogsForUser(int pageNumber = 1, int pageSize = 10, string? sortColumn = null, bool ascending = true, CancellationToken ct = default)
    {
        await using var context = await contextFactory.CreateDbContextAsync(ct);

        // TODO: Insert user filter

        if (pageNumber < 1) pageNumber = 1;
        if (pageSize < 1) pageSize = 10;

        // Apply sort based on column name, defaulting to LoggedAt descending
        IQueryable<ActionLog> query = context.ActionLogs
            .Include(al => al.Action)
            .Where(a => a.ActionedAt == null)
            .AsNoTracking();

        query = (sortColumn, ascending) switch
        {
            ("Action", true)                    => query.OrderBy(a => a.Action.Name),
            ("Action", false)                   => query.OrderByDescending(a => a.Action.Name),
            ("Flood Report Reference", true)    => query.OrderBy(a => a.ReportReference),
            ("Flood Report Reference", false)   => query.OrderByDescending(a => a.ReportReference),
            ("Logged At", true)                 => query.OrderBy(a => a.LoggedAt),
            ("Logged At", false)                => query.OrderByDescending(a => a.LoggedAt),
            ("Notes", true)                     => query.OrderBy(a => a.Note),
            ("Notes", false)                    => query.OrderByDescending(a => a.Note),
            _                                   => query.OrderByDescending(a => a.LoggedAt)
        };

        var totalCount = await query.CountAsync(ct);
        var skip = (pageNumber - 1) * pageSize;

        var results = await query
            .Skip(skip)
            .Take(pageSize)
            .ToListAsync(ct);

        var totalPages = (totalCount + pageSize - 1) / pageSize;

        return new PagedResult<ActionLog>(results, totalCount, pageSize, pageNumber, totalPages);
    }

    public async Task<GetResult<ActionLog>> GetActionLogById(Guid actionId, CancellationToken ct)
    {
        await using var context = await contextFactory.CreateDbContextAsync(ct);
        // TODO insert user filter
        var actionLog = await context.ActionLogs
            .Include(al => al.Action)
            .Where(a => a.Id == actionId)
            .FirstOrDefaultAsync(ct);

        return actionLog is not null ? GetResult<ActionLog>.Success(actionLog) : GetResult<ActionLog>.Failure(new[] { "Action log not found" });
    }

    public async Task<Guid?> GetAcknowledgeActionByReport(string reportRef, CancellationToken ct)
    {
        await using var context = await contextFactory.CreateDbContextAsync(ct);

        var actionDefinition = await context.ActionDefinitions
            .FirstOrDefaultAsync(a => a.Name == "ReportNew", ct);

        if (actionDefinition is null)
        {
            return null;
        }
        var action =  await context.ActionLogs
            .Where(a => a.ReportReference == reportRef && a.ActionId == actionDefinition.Id && a.ActionedAt == null)
            .FirstOrDefaultAsync(ct);

        if (action is null)
        {
            return null;
        }

        return action.Id;
    }

    public async Task<bool> AcknowledgeReport(Guid actionId, string currentUserDisplayName, CancellationToken ct)
    {
        await using var context = await contextFactory.CreateDbContextAsync(ct);

        try
        {
            var actionLog = await context.ActionLogs
                .FirstOrDefaultAsync(a => a.Id == actionId && a.ActionedAt == null, ct);

            if (actionLog is null)
            {
                return false;
            }

            actionLog.ActionedBy = currentUserDisplayName;
            actionLog.ActionedAt = DateTimeOffset.UtcNow;

            await context.SaveChangesAsync(ct);
            return true;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch
        {
            return false;
        }
    }
}
