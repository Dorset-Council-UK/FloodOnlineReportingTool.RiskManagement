using FloodOnlineReportingTool.Contracts;
using FloodOnlineReportingTool.Contracts.Shared;
using FloodOnlineReportingTool.Database.DbContexts;
using FloodOnlineReportingTool.Database.Migrations;
using FloodOnlineReportingTool.Database.Models.FloodEvents;
using FloodOnlineReportingTool.Database.Models.Lookups;
using FloodOnlineReportingTool.Database.Models.Messaging;
using FloodOnlineReportingTool.Database.Models.ResultModels;
using FloodOnlineReportingTool.Database.Models.SavedSearches;
using FloodOnlineReportingTool.GovNotify.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System.Data;
using System.Security.Cryptography;
using System.Text.Json;

namespace FloodOnlineReportingTool.Database.Repositories;

public class FloodEventRepository(
    IDbContextFactory<RiskManagementDbContext> contextFactory,
    IEventLogRepository eventLogRepository,
    ISavedSearchRepository savedSearchRepository,
    ICommonRepository commonRepository,
    IHostEnvironment environment,
    ILinkedFloodReportResolver linkedFloodReportResolver,
    ILogger<FloodEventRepository> logger
) : IFloodEventRepository
{
    private readonly JsonSerializerOptions _jsonOptions = JsonSerializerOptions.Web;

    public async Task<int> Count(CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        return await context.FloodEvents.CountAsync(cancellationToken);
    }

    public async Task<int> Count(string userId, CancellationToken cancellationToken)
    {
        // TODO: Add filter by user functions. This should include filtering by:
        // - Organisation of the user
        // - User range assigned to the user
        // - The users permission level (e.g. only show actions that the user has permissions to fulfil)

        throw new NotImplementedException();
    }

    public async Task<int> CountCreatedInPast30Days(CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        return await context.FloodEvents
            .Where(fe => fe.CreatedAt >= now.AddDays(-30) && fe.CreatedAt <= now)
            .CountAsync(cancellationToken);
    }

    public async Task<bool> Exists(Guid floodEventId, CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        return await context.FloodEvents
            .AsNoTracking()
            .IgnoreAutoIncludes()
            .AnyAsync(fe => fe.Id == floodEventId, cancellationToken);
    }

    public async Task<Result<FloodEvent?>> Create(FloodEvent floodEvent,
                                                  string eventBaseUrl,
                                                  string createdByUserEmail,
                                                  string createdByUserName,
                                                  Customer customer,
                                                  CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);

        var exists = await context.FloodEvents
            .AsNoTracking()
            .IgnoreAutoIncludes()
            .AnyAsync(fe => fe.Id == floodEvent.Id, cancellationToken);

        if (exists)
        {
            return Result<FloodEvent?>.Failure([$"A flood event with ID '{floodEvent.Id}' already exists."]);
        }

        var linkedSavedSearch = await savedSearchRepository.Get(floodEvent.SavedSearchId, cancellationToken);
        if (linkedSavedSearch is not null
            && linkedSavedSearch.ResultsFrom is not null
            && linkedSavedSearch.ResultsTo is not null
            && linkedSavedSearch.FloodSources.Count > 0)
        {
            context.FloodEvents.Add(floodEvent);
            var linkedFloodReports = await GetLinkedFloodReportReferences(linkedSavedSearch, cancellationToken);

            // Send a message to trigger the FloodEventCreated message
            var floodEventCreateMessageData = new FloodEventCreated(
                linkedSavedSearch.Reference,
                linkedSavedSearch.SearchTitle,
                floodEvent.RecordStatus,
                floodEvent.FloodStatus,
                floodEvent.InvestigationStatus,
                linkedSavedSearch.ResultsFrom.Value,
                linkedSavedSearch.ResultsTo.Value,
                [.. linkedSavedSearch.FloodSources],
                [.. linkedSavedSearch.LimitByOrganisation],
                [.. linkedSavedSearch.LimitByStatus],
                linkedFloodReports,
                customer
            );
            OutboxMessage floodEventCreatedMessage = new()
            {
                MessageType = nameof(FloodEventCreated),
                Message = JsonSerializer.Serialize(floodEventCreateMessageData, _jsonOptions),
                Status = MessageStatus.Pending,
            };
            context.OutboxMessages.Add(floodEventCreatedMessage);

            var eventUrl = $"{eventBaseUrl}/{linkedSavedSearch.Reference}";
            //send message to notify the creator of the flood event that it has been created
            
            NewFloodEventYoursNotification floodEventNotificationSelfMessageData = new()
            {
                DisplayName = createdByUserName,
                FromDevelopment = environment.IsDevelopment(),
                EmailAddress = createdByUserEmail,
                EventReference = linkedSavedSearch.Reference,
                EventTitle = linkedSavedSearch.SearchTitle,
                EventUrl = new Uri(eventUrl),
            };
            GovNotifyMessage floodEventNotifySelfMessage = new()
            {
                MessageType = nameof(NewFloodEventYoursNotification),
                Message = JsonSerializer.Serialize(floodEventNotificationSelfMessageData, _jsonOptions),
                Status = MessageStatus.Pending,
            };
            context.GovNotifyMessages.Add(floodEventNotifySelfMessage);

            //send message to notify the team that a new flood report has been created

            var allEmails = await commonRepository.GetAllEmails(cancellationToken);
            var floodStatuses = await commonRepository.GetFloodStatuses(cancellationToken);
            var floodStatusText = floodStatuses.FirstOrDefault(s => s.Id == floodEvent.FloodStatus)?.Text ?? string.Empty;
            foreach (var emailTeam in allEmails)
            {
                NewFloodEventTeamNotification message = new()
                {
                    EventStatus = floodStatusText,
                    FromDevelopment = environment.IsDevelopment(),
                    EmailAddress = emailTeam.Email,
                    EventReference = linkedSavedSearch.Reference,
                    EventTitle = linkedSavedSearch.SearchTitle,
                    EventUrl = eventUrl,
                };
                GovNotifyMessage govNotifyMessage = new()
                {
                    MessageType = nameof(NewFloodEventTeamNotification),
                    Message = JsonSerializer.Serialize(message, _jsonOptions),
                    Status = MessageStatus.Pending,
                };

                context.GovNotifyMessages.Add(govNotifyMessage);
            }

            await context.SaveChangesAsync(cancellationToken);

            if (floodEvent.InvestigationStatus == Section19StatusIds.Section19Required)
            {
                // Trigger an investigation request if not already done.
                var createEventLogResult = await eventLogRepository.CreateEventLogForFloodEvent(floodEvent.Id, Models.Enums.ActionEventTypes.TriggerInvestigation, customer, cancellationToken);
                if (!createEventLogResult.IsSuccess)
                {
                    return Result<FloodEvent?>.Failure(createEventLogResult.Errors);
                }
            }
        }
        else
        {
            return Result<FloodEvent?>.Failure([$"A flood event must have a start / end date and at least one source of flooding."]);
        }

        return Result<FloodEvent?>.Success(floodEvent);
    }

    public async Task<Result<FloodEvent?>> Update(Guid floodEventId, FloodEvent floodEvent, Customer customer, CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);

        var existingFloodEvent = await context.FloodEvents
            .AsNoTracking()
            .IgnoreAutoIncludes()
            .FirstOrDefaultAsync(fe => fe.Id == floodEventId, cancellationToken);

        if (existingFloodEvent is null)
        {
            return Result<FloodEvent?>.Failure([$"No flood event found with ID '{floodEventId}'."]);
        }
        FloodEvent? updatedFloodEvent = null;
        var linkedSavedSearch = await savedSearchRepository.Get(floodEvent.SavedSearchId, cancellationToken);
        if (linkedSavedSearch is not null
            && linkedSavedSearch.ResultsFrom is not null
            && linkedSavedSearch.ResultsTo is not null
            && linkedSavedSearch.FloodSources.Count > 0
            )
        {
            var linkedFloodReports = await GetLinkedFloodReportReferences(linkedSavedSearch, cancellationToken);
            updatedFloodEvent = existingFloodEvent with
            {
                // Id
                // Reference
                // CreatedAt

                EstimatedCommercialAffected = floodEvent.EstimatedCommercialAffected,
                EstimatedCommercialFlooded = floodEvent.EstimatedCommercialFlooded,
                EstimatedCommercialOther = floodEvent.EstimatedCommercialOther,
                EstimatedDisruptedUtilities = floodEvent.EstimatedDisruptedUtilities,
                EstimatedNoElectric = floodEvent.EstimatedNoElectric,
                EstimatedNoFoul = floodEvent.EstimatedNoFoul,
                EstimatedNoGas = floodEvent.EstimatedNoGas,
                EstimatedNoWaterSupply = floodEvent.EstimatedNoWaterSupply,
                EstimatedResidentialAffected = floodEvent.EstimatedResidentialAffected,
                EstimatedResidentialFlooded = floodEvent.EstimatedResidentialFlooded,
                EstimatedResidentialOther = floodEvent.EstimatedResidentialOther,
                EstimatedTotalExternalOnly = floodEvent.EstimatedTotalExternalOnly,
                EstimatedTotalInternallyFlooded = floodEvent.EstimatedTotalInternallyFlooded,
                EstimatedUninhabitable = floodEvent.EstimatedUninhabitable,
                EstimatedVulnerable = floodEvent.EstimatedVulnerable,
                FloodExtentConfidence = floodEvent.FloodExtentConfidence,
                FloodStatus = floodEvent.FloodStatus,
                InvestigationStatus = floodEvent.InvestigationStatus,
                MitigationTaken = floodEvent.MitigationTaken,
                RecordStatus = floodEvent.RecordStatus,
                StatusNote = floodEvent.StatusNote,
            };

            var investigationStatusChanged = existingFloodEvent.InvestigationStatus != floodEvent.InvestigationStatus;
            context.FloodEvents.Update(updatedFloodEvent);

            // Send a message to trigger the FloodEventUpdated message
            var outMessage = new FloodEventUpdated(
                linkedSavedSearch.Reference,
                linkedSavedSearch.SearchTitle,
                floodEvent.RecordStatus,
                floodEvent.FloodStatus,
                floodEvent.InvestigationStatus,
                linkedSavedSearch.ResultsFrom.Value,
                linkedSavedSearch.ResultsTo.Value,
                [.. linkedSavedSearch.FloodSources],
                [.. linkedSavedSearch.LimitByOrganisation],
                [.. linkedSavedSearch.LimitByStatus],
                linkedFloodReports,
                null,
                customer
             );
            OutboxMessage outboxMessage = new()
            {
                MessageType = nameof(FloodEventUpdated),
                Message = JsonSerializer.Serialize(outMessage, _jsonOptions),
                Status = MessageStatus.Pending,
            };
            context.OutboxMessages.Add(outboxMessage);
            await context.SaveChangesAsync(cancellationToken);

            if (investigationStatusChanged && floodEvent.InvestigationStatus == Section19StatusIds.Section19Required)
            {
                var createEventLogResult = await eventLogRepository.CreateEventLogForFloodEvent(
                    floodEventId,
                    Models.Enums.ActionEventTypes.TriggerInvestigation,
                    customer,
                    cancellationToken);

                if (!createEventLogResult.IsSuccess)
                {
                    return Result<FloodEvent?>.Failure(createEventLogResult.Errors);
                }
            }
        }
        else
        {
            return Result<FloodEvent?>.Failure([$"A flood event must have a start / end date and at least one source of flooding."]);
        }

        // update event log?
        return Result<FloodEvent?>.Success(updatedFloodEvent);
    }

    public async Task<bool> UpdateRecordStatus(Guid floodEventId, Guid status, Customer customer, CancellationToken cancellationToken)
    {
        var result = await UpdateStatusAsync(
            floodEventId,
            status,
            floodEvent => floodEvent.RecordStatus,
            (floodEvent, newStatus) => floodEvent.RecordStatus = newStatus,
            customer,
            cancellationToken);

        return result.IsSuccess;
    }

    public async Task<bool> UpdateFloodStatus(Guid floodEventId, Guid status, Customer customer, CancellationToken cancellationToken)
    {
        var result = await UpdateStatusAsync(
            floodEventId,
            status,
            floodEvent => floodEvent.FloodStatus,
            (floodEvent, newStatus) => floodEvent.FloodStatus = newStatus,
            customer,
            cancellationToken);

        return result.IsSuccess;
    }

    public async Task<bool> UpdateInvestigationStatus(Guid floodEventId, Guid status, Customer customer, CancellationToken cancellationToken)
    {
        var result = await UpdateStatusAsync(
            floodEventId,
            status,
            floodEvent => floodEvent.InvestigationStatus,
            (floodEvent, newStatus) => floodEvent.InvestigationStatus = newStatus,
            customer,
            cancellationToken);

        if (!result.IsSuccess || !result.StatusChanged)
        {
            return result.IsSuccess;
        }

        if (status == Section19StatusIds.Section19Required)
        {
            var createEventLogResult = await eventLogRepository.CreateEventLogForFloodEvent(
                floodEventId,
                Models.Enums.ActionEventTypes.TriggerInvestigation,
                customer,
                cancellationToken);

            if (!createEventLogResult.IsSuccess)
            {
                logger.LogWarning(
                    "Flood event status was saved, but the Section 19 investigation event log could not be created for flood event {FloodEventId}: {Errors}",
                    floodEventId,
                    string.Join("; ", createEventLogResult.Errors));
            }
        }

        return true;
    }

    private async Task<(bool IsSuccess, bool StatusChanged)> UpdateStatusAsync(
        Guid floodEventId,
        Guid status,
        Func<FloodEvent, Guid> getCurrentStatus,
        Action<FloodEvent, Guid> setStatus,
        Customer customer,
        CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);

        var existingFloodEvent = await context.FloodEvents
            .IgnoreAutoIncludes()
            .FirstOrDefaultAsync(fe => fe.Id == floodEventId, cancellationToken);

        if (existingFloodEvent is null)
        {
            return (false, false);
        }

        var statusChanged = getCurrentStatus(existingFloodEvent) != status;
        if (!statusChanged)
        {
            return (true, false);
        }

        setStatus(existingFloodEvent, status);

        var linkedSavedSearch = await savedSearchRepository.Get(existingFloodEvent.SavedSearchId, cancellationToken);
        if (linkedSavedSearch is not null
            && linkedSavedSearch.ResultsFrom is not null
            && linkedSavedSearch.ResultsTo is not null
            && linkedSavedSearch.FloodSources.Count > 0)
        {
            var linkedFloodReports = await GetLinkedFloodReportReferences(linkedSavedSearch, cancellationToken);
            var outMessage = new FloodEventUpdated(
                linkedSavedSearch.Reference,
                linkedSavedSearch.SearchTitle,
                existingFloodEvent.RecordStatus,
                existingFloodEvent.FloodStatus,
                existingFloodEvent.InvestigationStatus,
                linkedSavedSearch.ResultsFrom.Value,
                linkedSavedSearch.ResultsTo.Value,
                [.. linkedSavedSearch.FloodSources],
                [.. linkedSavedSearch.LimitByOrganisation],
                [.. linkedSavedSearch.LimitByStatus],
                linkedFloodReports,
                null,
                customer
            );

            context.OutboxMessages.Add(new OutboxMessage
            {
                MessageType = nameof(FloodEventUpdated),
                Message = JsonSerializer.Serialize(outMessage, _jsonOptions),
                Status = MessageStatus.Pending,
            });
        }

        await context.SaveChangesAsync(cancellationToken);
        return (true, true);
    }

    private async Task<IReadOnlyCollection<string>> GetLinkedFloodReportReferences(SavedSearch savedSearch, CancellationToken cancellationToken)
    {
        return await linkedFloodReportResolver.GetLinkedFloodReportReferences(savedSearch, cancellationToken);
    }

    public async Task<(bool IsSuccess, string? MediaReference)> CreateMediaUrl(Guid floodEventId, DateTimeOffset mediaExpiry, CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);

        var existingFloodEvent = await context.FloodEvents
            .IgnoreAutoIncludes()
            .FirstOrDefaultAsync(fe => fe.Id == floodEventId, cancellationToken);

        if (existingFloodEvent is null)
        {
            return (false, null);
        }

        if (!string.IsNullOrEmpty(existingFloodEvent.MediaReference))
        {
            return (false, existingFloodEvent.MediaReference);
        }

        existingFloodEvent.MediaReference = Convert.ToHexString(RandomNumberGenerator.GetBytes(5)).ToUpperInvariant();
        existingFloodEvent.MediaReferenceExpiration = mediaExpiry;
        existingFloodEvent.MediaUploadLock = false;

        await context.SaveChangesAsync(cancellationToken);

        return (true, existingFloodEvent.MediaReference);
    }

    /// <summary>
    /// Sets whether public media upload is locked for the flood event.
    /// </summary>
    public async Task<bool> SetMediaUploadLock(Guid floodEventId, bool isLocked, CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);

        var existingFloodEvent = await context.FloodEvents
            .IgnoreAutoIncludes()
            .FirstOrDefaultAsync(fe => fe.Id == floodEventId, cancellationToken);

        if (existingFloodEvent is null || string.IsNullOrWhiteSpace(existingFloodEvent.MediaReference))
        {
            return false;
        }

        existingFloodEvent.MediaUploadLock = isLocked;
        await context.SaveChangesAsync(cancellationToken);

        return true;
    }

    /// <summary>
    /// Updates the public media URL expiry for the flood event.
    /// </summary>
    public async Task<bool> UpdateMediaUrlExpiry(Guid floodEventId, DateTimeOffset mediaExpiry, CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);

        var existingFloodEvent = await context.FloodEvents
            .IgnoreAutoIncludes()
            .FirstOrDefaultAsync(fe => fe.Id == floodEventId, cancellationToken);

        if (existingFloodEvent is null || string.IsNullOrWhiteSpace(existingFloodEvent.MediaReference))
        {
            return false;
        }

        existingFloodEvent.MediaReferenceExpiration = mediaExpiry;
        await context.SaveChangesAsync(cancellationToken);

        return true;
    }

    public async Task<IList<EventStatus>> GetEventStatuses(CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        return await context.EventStatuses
            .AsNoTracking()
            .OrderBy(es => es.Order)
            .ToListAsync(cancellationToken);
    }

    public async Task<GetResult<FloodEvent>> GetBySearchReference(
        string searchReference,
        int targetSrid,
        CancellationToken cancellationToken
        )
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);

        var floodEvent = await context.FloodEvents
            .AsNoTracking()
            .IgnoreAutoIncludes()
            .Include(e => e.MediaItems)
            .Include(e => e.SavedSearch)
            .Where(e => e.SavedSearch.Reference == searchReference)
            .FirstOrDefaultAsync(cancellationToken);

        if (floodEvent is null)
        {
            return GetResult<FloodEvent>.Failure([$"No flood event found with search reference '{searchReference}'."]);
        }

        // Transform geometry if a different SRID is requested
        if (targetSrid != 27700 && floodEvent.SavedSearch.Geom is not null)
        {
            var transformedGeom = await GetTransformedGeometry(
                floodEvent.SavedSearchId,
                targetSrid,
                cancellationToken);

            floodEvent = floodEvent with
            {
                SavedSearch = floodEvent.SavedSearch with
                {
                    Geom = transformedGeom
                }
            };
        }

        return GetResult<FloodEvent>.Success(floodEvent);
    }

    public async Task<FloodEvent> GetFloodEventById(Guid floodEventId, CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        var floodEvent = await context.FloodEvents
            .AsNoTracking()
            .IgnoreAutoIncludes()
            .Include(e => e.SavedSearch)
            .Include(e => e.MediaItems)
            .FirstOrDefaultAsync(e => e.Id == floodEventId, cancellationToken);
        if (floodEvent is null)
        {
            throw new InvalidOperationException($"No flood event found with ID '{floodEventId}'.");
        }
        return floodEvent;
    }

    public async Task<FloodEvent?> GetFloodEventByMediaUploadReference(string mediaUploadReference, CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        var floodEvent = await context.FloodEvents
            .AsNoTracking()
            .IgnoreAutoIncludes()
            .FirstOrDefaultAsync(e => e.MediaReference == mediaUploadReference, cancellationToken);
        return floodEvent;
    }

    private async Task<NetTopologySuite.Geometries.MultiPolygon?> GetTransformedGeometry(
        Guid savedSearchId,
        int targetSrid,
        CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);

        var connection = context.Database.GetDbConnection();
        await using var command = connection.CreateCommand();

        command.CommandText = """
        SELECT ST_Multi(ST_Transform("Geom", @targetSrid))
        FROM "SavedSearches"
        WHERE "Id" = @savedSearchId
        """;

        var savedSearchIdParameter = command.CreateParameter();
        savedSearchIdParameter.ParameterName = "savedSearchId";
        savedSearchIdParameter.Value = savedSearchId;
        command.Parameters.Add(savedSearchIdParameter);

        var targetSridParameter = command.CreateParameter();
        targetSridParameter.ParameterName = "targetSrid";
        targetSridParameter.Value = targetSrid;
        command.Parameters.Add(targetSridParameter);

        if (connection.State != ConnectionState.Open)
        {
            await connection.OpenAsync(cancellationToken);
        }

        var result = await command.ExecuteScalarAsync(cancellationToken);

        return result as NetTopologySuite.Geometries.MultiPolygon;
    }

    public async Task<List<FloodEvent>> GetFloodEventsFromPast30Days(CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);

        return await context.FloodEvents
            .AsNoTracking()
            .IgnoreAutoIncludes()
            .Include(fe => fe.SavedSearch)
            .Where(fe => fe.CreatedAt >= now.AddDays(-30) && fe.CreatedAt <= now)
            .OrderByDescending(fe => fe.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<IList<FloodEvent>> GetOverlapping(SavedSearch searchCriteria, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(searchCriteria);

        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);

        // SQL query (Multiple Where = AND queries)
        var query = context.FloodEvents
            .AsNoTracking()
            .IgnoreAutoIncludes()
            .Include(fe => fe.SavedSearch)
            .Where(fe => fe.SavedSearch.Id != searchCriteria.Id && fe.SavedSearch.Reference != searchCriteria.Reference); // exclude the current search's own flood event

        // Dates partially or fully overlap
        if (searchCriteria.ResultsFrom is not null)
        {
            var from = searchCriteria.ResultsFrom.Value;
            query = query.Where(fe => fe.SavedSearch.ResultsTo == null || fe.SavedSearch.ResultsTo >= from);
        }

        if (searchCriteria.ResultsTo is not null)
        {
            var to = searchCriteria.ResultsTo.Value;
            query = query.Where(fe => fe.SavedSearch.ResultsFrom == null || fe.SavedSearch.ResultsFrom <= to);
        }

        // Geometry partially or fully overlaps (interiors intersect, only touching boundaries is not an overlap)
        if (searchCriteria.Geom is not null)
        {
            var geom = searchCriteria.Geom;
            query = query.Where(fe => fe.SavedSearch.Geom == null || (fe.SavedSearch.Geom.Intersects(geom) && !fe.SavedSearch.Geom.Touches(geom)));
        }

        var results = await query
            .OrderByDescending(fe => fe.CreatedAt)
            .ToListAsync(cancellationToken);

        // EF Core does not pass database nulls through the collection value converter.
        for (var i = 0; i < results.Count; i++)
        {
            var floodEvent = results[i];
            if (floodEvent.SavedSearch.FloodSources is null)
            {
                results[i] = floodEvent with
                {
                    SavedSearch = floodEvent.SavedSearch with { FloodSources = [] }
                };
            }
        }

        var searchSources = searchCriteria.FloodSources ?? [];
        if (searchSources.Count == 0)
        {
            return results;
        }

        // An event with no specified sources matches any search source.
        var overlappingEvents = results.Where(floodEvent =>
            floodEvent.SavedSearch.FloodSources.Count == 0 ||
            floodEvent.SavedSearch.FloodSources.Intersect(searchSources).Any());

        return overlappingEvents.ToList();
    }
}
