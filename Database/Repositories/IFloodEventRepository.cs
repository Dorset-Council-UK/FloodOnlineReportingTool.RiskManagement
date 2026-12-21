using FloodOnlineReportingTool.Contracts.Shared;
using FloodOnlineReportingTool.Database.Models.FloodEvents;
using FloodOnlineReportingTool.Database.Models.Lookups;
using FloodOnlineReportingTool.Database.Models.ResultModels;
using FloodOnlineReportingTool.Database.Models.SavedSearches;

namespace FloodOnlineReportingTool.Database.Repositories;

public interface IFloodEventRepository
{
    /// <summary>
    /// Count the number of flood events
    /// </summary>
    Task<int> Count(CancellationToken cancellationToken);

    /// <summary>
    /// Count the number of flood events for the user
    /// </summary>
    Task<int> Count(string userId, CancellationToken cancellationToken);

    /// <summary>
    /// Count the number of flood events created in the past 30 days
    /// </summary>
    Task<int> CountCreatedInPast30Days(CancellationToken cancellationToken);

    /// <summary>
    /// Does the flood event exist using the ID
    /// </summary>
    Task<bool> Exists(Guid floodEventId, CancellationToken cancellationToken);

    /// <summary>
    /// Create a flood event
    /// </summary>
    /// <returns>A result pattern with the new flood event, or a list of errors.</returns>
    Task<Result<FloodEvent?>> Create(FloodEvent floodEvent,
                                     string eventUrl,
                                     string createdByUserEmail,
                                     string createdByUserName,
                                     Customer customer,
                                     CancellationToken cancellationToken);

    /// <summary>
    /// Update the flood event using the ID
    /// </summary>
    /// <returns>A result pattern with the updated flood event, or a list of errors.</returns>
    Task<Result<FloodEvent?>> Update(Guid floodEventId, FloodEvent floodEvent, Customer customer, CancellationToken cancellationToken);

    Task<bool> UpdateRecordStatus(Guid floodEventId, Guid Status, Customer customer, CancellationToken cancellationToken);

    Task<bool> UpdateFloodStatus(Guid floodEventId, Guid Status, Customer customer, CancellationToken cancellationToken);

    Task<bool> UpdateInvestigationStatus(Guid floodEventId, Guid Status, Customer customer, CancellationToken cancellationToken);

    Task<IList<EventStatus>> GetEventStatuses(CancellationToken cancellationToken);

    Task<GetResult<FloodEvent>> GetBySearchReference(string searchReference, int targetSrid, CancellationToken cancellationToken);

    Task<FloodEvent> GetFloodEventById(Guid floodEventId, CancellationToken cancellationToken);
    Task<FloodEvent?> GetFloodEventByMediaUploadReference(string mediaUploadReference, CancellationToken cancellationToken);

    Task<(bool IsSuccess, string? MediaReference)> CreateMediaUrl(Guid floodEventId, DateTimeOffset mediaExpiry, CancellationToken cancellationToken);

    /// <summary>
    /// Sets whether public media upload is locked for the flood event.
    /// </summary>
    Task<bool> SetMediaUploadLock(Guid floodEventId, bool isLocked, CancellationToken cancellationToken);

    /// <summary>
    /// Updates the public media URL expiry for the flood event.
    /// </summary>
    Task<bool> UpdateMediaUrlExpiry(Guid floodEventId, DateTimeOffset mediaExpiry, CancellationToken cancellationToken);

    Task<List<FloodEvent>> GetFloodEventsFromPast30Days(CancellationToken cancellationToken);

    /// <summary>
    /// Get the flood events which overlap with the search criteria.
    /// </summary>
    /// <remarks>
    ///     <para>An overlap is when all of the following are true:</para>
    ///     <list type="bullet">
    ///         <item>The geometry partially or fully overlaps</item>
    ///         <item>The dates partially or fully overlap</item>
    ///         <item>There is at least one source of flooding that is the same</item>
    ///     </list>
    ///     <para>Missing criteria (no geometry, no date, or no flood sources) are treated as unrestricted.</para>
    ///     <para>Returned events have an empty flood source collection when the stored value is null.</para>
    ///     <para>The flood event linked to the saved search with the same reference as the search criteria is excluded.</para>
    /// </remarks>
    Task<IList<FloodEvent>> GetOverlapping(SavedSearch searchCriteria, CancellationToken cancellationToken);
}
