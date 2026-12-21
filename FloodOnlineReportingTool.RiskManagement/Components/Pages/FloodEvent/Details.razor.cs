using FloodOnlineReportingTool.Database.Models.Enums;
using FloodOnlineReportingTool.Database.Models.Lookups;
using FloodOnlineReportingTool.Database.Models.SavedSearches;
using FloodOnlineReportingTool.Database.Repositories;
using FloodOnlineReportingTool.RiskManagement.Authorization;
using FloodOnlineReportingTool.RiskManagement.Models.Event;
using FloodOnlineReportingTool.RiskManagement.Models.Order;
using FloodOnlineReportingTool.RiskManagement.Options;
using FloodOnlineReportingTool.RiskManagement.Services.SavedStates;
using GdsBlazorComponents;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.Options;
using System.Globalization;
using System.Security.Claims;

namespace FloodOnlineReportingTool.RiskManagement.Components.Pages.FloodEvent;

public partial class Details(
    ILogger<Details> logger,
    NavigationManager navigationManager,
    ICommonRepository commonRepository,
    IFloodEventRepository floodEventRepository,
    IFloodEventState floodEventState,
    ISavedSearchRepository savedSearchRepository,
    IAuthorizationService authorizationService,
    IOptions<RiskManagementOptions> options
) : IAsyncDisposable
{
    [Parameter]
    public string? SearchReference { get; set; }
    [Parameter]
    public bool Overview { get; set; } = false;

    [CascadingParameter]
    public Task<AuthenticationState>? AuthenticationState { get; set; }

    private ICollection<FloodStatus> _floodStatuses = [];
    private ICollection<EventStatus> _eventStatuses = [];
    private ICollection<InvestigationStatus> _investigationStatuses = [];

    private readonly CancellationTokenSource _cts = new();
    private EditContext? EditContext;
    private EventDetailsViewModel Model = default!;
    private ValidationMessageStore MessageStore = default!;
    private bool _redirectingToSearchOptions;

    protected override async Task OnInitializedAsync()
    {
        if (string.IsNullOrWhiteSpace(SearchReference))
        {
            logger.LogInformation("No search reference provided in query parameters. Unable to load search results.");
            navigationManager.NavigateTo(SearchPages.Options.Url);
            _redirectingToSearchOptions = true;
            return;
        }

        // Don't get any data if you don't have permission
        AuthenticationState? authState;
        if (AuthenticationState is null)
        {
            logger.LogWarning("Attempt to access flood event details without authentication");
            return;
        } else
        {
            authState = await AuthenticationState;
            if (!authState.User.IsAuthenticated)
            {
                logger.LogWarning("Attempt to access flood event details without authentication");
                return;
            }
        }
        
        var writerPolicyCheck = await authorizationService.AuthorizeAsync(authState.User, PolicyNames.Writer);
        var hasWriterPolicy = writerPolicyCheck.Succeeded;

        if (hasWriterPolicy)
        {
            // Setup model and edit context
            Model = await GetModel();
            EditContext = new(Model);
            EditContext.SetFieldCssClassProvider(new GdsFieldCssClassProvider());
            MessageStore = new ValidationMessageStore(EditContext);

            // Pre-populate the search title if it's empty
            await PopulateSearchTitle();

            floodEventState.SetEventDetails(Model);
            await PopulateEventEstimates();

            // Load the options
            _floodStatuses = await commonRepository.GetFloodStatuses(_cts.Token);
            _eventStatuses = await floodEventRepository.GetEventStatuses(_cts.Token);
            _investigationStatuses = await commonRepository.GetInvestigationStatuses(_cts.Token);
        }
    }

    private async Task<EventDetailsViewModel> GetModel()
    {
        // SearchReference is needed for model state and saved search
        if (string.IsNullOrWhiteSpace(SearchReference))
        {
            // default view model with default values
            return new EventDetailsViewModel();
        }

        // First try to get the model from the state
        var modelState = floodEventState.Details;
        if (modelState is not null
            && modelState.SearchReference.Equals(SearchReference, StringComparison.OrdinalIgnoreCase))
        {
            return modelState;
        }

        // The reference changed, so stale details and estimates must not be merged with this search.
        floodEventState.SetEventDetails(null);
        floodEventState.SetEventEstimates(null);

        // Next try to get the saved search from the database
        var savedSearch = await savedSearchRepository.Get(SearchReference, _cts.Token);
        if (savedSearch is not null)
        {
            return new EventDetailsViewModel(savedSearch);
        }

        // When no model state, and no saved search in the database
        return new EventDetailsViewModel
        {
            SearchReference = SearchReference,
        };
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            await _cts.CancelAsync();
            _cts.Dispose();
        }
        catch (OperationCanceledException)
        {
            // Expected during normal cancellation; no action required.
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "An unexpected error occurred while disposing {ComponentName}.", nameof(Details));
        }

        GC.SuppressFinalize(this);
    }

    private async Task OnValidSubmit()
    {
        AuthenticationState? authState;
        if (AuthenticationState is null)
        {
            logger.LogWarning("Attempt to save flood event details without authentication");
            return;
        }
        else
        {
            authState = await AuthenticationState;
            if (!authState.User.IsAuthenticated)
            {
                logger.LogWarning("Attempt to save flood event details without authentication");
                return;
            }
        }

        // Save the record
        if (EditContext is null || string.IsNullOrWhiteSpace(SearchReference))
        {
            return;
        }

        var errorFieldIdentifier = EditContext.Field(nameof(Model.SearchReference));

        var savedSearch = await savedSearchRepository.Get(SearchReference, _cts.Token);
        if (savedSearch is null)
        {
            MessageStore.Add(errorFieldIdentifier, "The saved search could not be found. Please go back and try again.");
            EditContext.NotifyValidationStateChanged();
            return;
        }

        if (savedSearch.FloodEventId is null)
        {
            savedSearch.SearchTitle = Model.SearchTitle;
            savedSearch.UpdatedBy = await GetUserName();
            var updateSavedSearchTitleResult = await savedSearchRepository.Update(SearchReference, savedSearch, _cts.Token);
            if (!updateSavedSearchTitleResult.IsSuccess)
            {
                foreach (var error in updateSavedSearchTitleResult.Errors)
                {
                    MessageStore.Add(errorFieldIdentifier, error);
                }
                EditContext.NotifyValidationStateChanged();
                return;
            }
        }

        var newFloodEvent = Model.ToFloodEvent(savedSearch.Id, Model, floodEventState.Estimates);

        if (savedSearch.FloodEventId is Guid floodEventId)
        {
            var updatedFloodEvent = newFloodEvent with { Id = floodEventId };
            var updateResult = await floodEventRepository.Update(floodEventId, updatedFloodEvent, options.Value.Customer, _cts.Token);
            if (!updateResult.IsSuccess)
            {
                foreach (var error in updateResult.Errors)
                {
                    MessageStore.Add(errorFieldIdentifier, error);
                }
                EditContext.NotifyValidationStateChanged();
                return;
            }

            if (updateResult.Value is null)
            {
                MessageStore.Add(errorFieldIdentifier, "The flood event could not be updated.");
                EditContext.NotifyValidationStateChanged();
                return;
            }
        }
        else
        {
            var eventBaseUrl = navigationManager.BaseUri.TrimEnd('/') + "/" + EventPages.View.Url;
            var createdByUserEmail = authState.User.Email;
            var createdByUserName = authState.User.DisplayName;
            var createResult = await floodEventRepository.Create(newFloodEvent, eventBaseUrl, createdByUserEmail, createdByUserName, options.Value.Customer, _cts.Token);
            if (!createResult.IsSuccess)
            {
                foreach (var error in createResult.Errors)
                {
                    MessageStore.Add(errorFieldIdentifier, error);
                }
                EditContext.NotifyValidationStateChanged();
                return;
            }

            if (createResult.Value is null)
            {
                MessageStore.Add(errorFieldIdentifier, "The flood event could not be created.");
                EditContext.NotifyValidationStateChanged();
                return;
            }

            savedSearch.FloodEventId = createResult.Value.Id;
            Model.FloodEventId = createResult.Value.Id;
        }

        if (savedSearch.FloodEventId is null)
        {
            MessageStore.Add(errorFieldIdentifier, "The flood event could not be saved.");
            EditContext.NotifyValidationStateChanged();
            return;
        }

        savedSearch.SearchTitle = Model.SearchTitle;
        savedSearch.UpdatedBy = await GetUserName();
        var updateSavedSearchResult = await savedSearchRepository.Update(SearchReference, savedSearch, _cts.Token);
        if (!updateSavedSearchResult.IsSuccess)
        {
            foreach (var error in updateSavedSearchResult.Errors)
            {
                MessageStore.Add(errorFieldIdentifier, error);
            }
            EditContext.NotifyValidationStateChanged();
            return;
        }

        // Clear the locally stored event details and estimates after saving.
        floodEventState.SetEventDetails(null);
        floodEventState.SetEventEstimates(null);
        navigationManager.NavigateTo($"{EventPages.View.Url}/{SearchReference}");
    }

    private async Task<string?> GetUserName()
    {
        if (AuthenticationState is null)
        {
            return null;
        }

        var authState = await AuthenticationState;
        return authState.User.DisplayName;
    }

    private async Task PopulateEventEstimates()
    {
        if (floodEventState.Estimates is not null
            && string.Equals(floodEventState.Estimates.SearchReference, SearchReference, StringComparison.OrdinalIgnoreCase))
        {
            // State is the source of unsaved edits, so do not replace or clear it based on database values.
            return;
        }

        floodEventState.SetEventEstimates(null);

        var savedSearch = await savedSearchRepository.Get(SearchReference, _cts.Token);
        if (savedSearch?.FloodEvent is null)
        {
            return;
        }

        var estimates = new EventEstimatesViewModel().ToModel(savedSearch);
        if (HasEstimateValues(estimates))
        {
            floodEventState.SetEventEstimates(estimates);
        }
    }

    private static bool HasEstimateValues(EventEstimatesViewModel estimates)
    {
        return estimates.EstimatedResidentialAffected != 0
            || estimates.EstimatedResidentialFlooded != 0
            || estimates.EstimatedResidentialOther != 0
            || estimates.EstimatedCommercialAffected != 0
            || estimates.EstimatedCommercialFlooded != 0
            || estimates.EstimatedCommercialOther != 0
            || estimates.EstimatedNoElectric != 0
            || estimates.EstimatedNoGas != 0
            || estimates.EstimatedNoFoul != 0
            || estimates.EstimatedNoWaterSupply != 0
            || estimates.FloodExtentConfidence is not null
                && estimates.FloodExtentConfidence != ConfidenceOptions.Unknown;
    }

    private async Task PopulateSearchTitle()
    {
        // don't populate the title if it already has one
        if (!string.IsNullOrWhiteSpace(Model.SearchTitle))
        {
            return;
        }

        var (fromDate, toDate, floodSources) = await GetTitleParts();

        // Now build the title using from date, to date and flood sources
        var titleParts = new List<string>();

        // Get year and month from search dates
        DateTimeOffset? floodDate = fromDate ?? toDate;
        if (floodDate.HasValue)
        {
            titleParts.Add(floodDate.Value.Year.ToString(CultureInfo.InvariantCulture));
            titleParts.Add(floodDate.Value.ToString("MMMM", CultureInfo.InvariantCulture));
        }
        else
        {
            titleParts.Add("[Add the date]");
        }

        // Add placeholder text for user to add a location
        titleParts.Add("[Add the location]");

        // Get flood type(s) from flood sources
        if (floodSources.Count > 0)
        {
            var selectedFloodSourceIds = floodSources.ToHashSet();
            var floodProblems = await commonRepository.GetFloodProblems("Primary", _cts.Token);
            var selectedSources = floodProblems
                .Where(fp => selectedFloodSourceIds.Contains(fp.Id))
                .Select(fp => fp.TypeName)
                .Where(name => !string.IsNullOrEmpty(name))
                .ToList();

            if (selectedSources.Count > 0)
            {
                titleParts.Add($"({string.Join(", ", selectedSources)})");
            }
        }
        else
        {
            titleParts.Add("(Flood type unknown)");
        }

        if (titleParts.Count > 0)
        {
            Model.SearchTitle = string.Join(' ', titleParts);
        }
    }

    /// <summary>
    ///     <para>Try to get the parts needed for the title from the saved search</para>
    ///     <para>The parts needed are from date, to date and flood sources</para>
    ///     <para>If nothing is available return nulls and an empty collection</para>
    /// </summary>
    private async Task<(DateTimeOffset? fromDate, DateTimeOffset? toDate, ICollection<Guid> floodSources)> GetTitleParts()
    {
        if (!string.IsNullOrWhiteSpace(SearchReference))
        {
            // Get the saved search from database
            SavedSearch? savedSearch = await savedSearchRepository.Get(SearchReference, _cts.Token);
            if (savedSearch != null)
            {
                // Parts from the saved search
                return (savedSearch.ResultsFrom, savedSearch.ResultsTo, savedSearch.FloodSources);
            }
        }

        return (null, null, []);
    }

    private async Task GoToEstimates()
    {
        if (EditContext is null || string.IsNullOrWhiteSpace(SearchReference))
        {
            return;
        }

        if (!await EditContext.ValidateAsync())
        {
            return;
        }

        if (floodEventState.HasEstimates && string.Equals(floodEventState.Estimates?.SearchReference, SearchReference, StringComparison.Ordinal))
        {
            var estimates = floodEventState.Estimates;
            estimates?.EstimatedTotalInternallyFlooded = Model.EstimatedTotalInternallyFlooded;
            estimates?.EstimatedTotalExternalOnly = Model.EstimatedTotalExternalOnly;
            estimates?.EstimatedDisruptedUtilities = Model.EstimatedDisruptedUtilities;
            if (estimates is not null)
            {
                estimates.SearchTitle = Model.SearchTitle;
            }
            floodEventState.SetEventEstimates(estimates);
        }
        else
        {
            var savedSearch = await savedSearchRepository.Get(SearchReference, _cts.Token);
            EventEstimatesViewModel estimates;
            if (savedSearch != null)
            {
                estimates = new();

                estimates = estimates.ToModel(savedSearch);
                estimates.EstimatedTotalInternallyFlooded = Model.EstimatedTotalInternallyFlooded;
                estimates.EstimatedTotalExternalOnly = Model.EstimatedTotalExternalOnly;
                estimates.EstimatedDisruptedUtilities = Model.EstimatedDisruptedUtilities;
                estimates.SearchTitle = Model.SearchTitle;
                estimates.SearchReference = SearchReference;
            } else
            {
                estimates = new EventEstimatesViewModel
                {
                    EstimatedTotalInternallyFlooded = Model.EstimatedTotalInternallyFlooded,
                    EstimatedTotalExternalOnly = Model.EstimatedTotalExternalOnly,
                    EstimatedDisruptedUtilities = Model.EstimatedDisruptedUtilities,
                    SearchTitle = Model.SearchTitle,
                    SearchReference = SearchReference,
                };
            }

            floodEventState.SetEventEstimates(estimates);
        }

        navigationManager.NavigateTo($"{EventPages.Estimates.Url}/{SearchReference}");
    }
    private async Task GoToUpload()
    {
        if (EditContext is null || string.IsNullOrWhiteSpace(SearchReference))
        {
            return;
        }

        if (!await EditContext.ValidateAsync())
        {
            return;
        }

        if (floodEventState.HasEstimates && string.Equals(floodEventState.Estimates?.SearchReference, SearchReference, StringComparison.Ordinal))
        {
            var estimates = floodEventState.Estimates;
            estimates?.EstimatedTotalInternallyFlooded = Model.EstimatedTotalInternallyFlooded;
            estimates?.EstimatedTotalExternalOnly = Model.EstimatedTotalExternalOnly;
            estimates?.EstimatedDisruptedUtilities = Model.EstimatedDisruptedUtilities;
            if (estimates is not null)
            {
                estimates.SearchTitle = Model.SearchTitle;
            }
            floodEventState.SetEventEstimates(estimates);
        }
        else
        {
            var savedSearch = await savedSearchRepository.Get(SearchReference, _cts.Token);
            EventEstimatesViewModel estimates;
            if (savedSearch != null)
            {
                estimates = new();

                estimates = estimates.ToModel(savedSearch);
                estimates.EstimatedTotalInternallyFlooded = Model.EstimatedTotalInternallyFlooded;
                estimates.EstimatedTotalExternalOnly = Model.EstimatedTotalExternalOnly;
                estimates.EstimatedDisruptedUtilities = Model.EstimatedDisruptedUtilities;
                estimates.SearchTitle = Model.SearchTitle;
                estimates.SearchReference = SearchReference;
            }
            else
            {
                estimates = new EventEstimatesViewModel
                {
                    EstimatedTotalInternallyFlooded = Model.EstimatedTotalInternallyFlooded,
                    EstimatedTotalExternalOnly = Model.EstimatedTotalExternalOnly,
                    EstimatedDisruptedUtilities = Model.EstimatedDisruptedUtilities,
                    SearchTitle = Model.SearchTitle,
                    SearchReference = SearchReference,
                };
            }

            floodEventState.SetEventEstimates(estimates);
        }

        navigationManager.NavigateTo($"{EventPages.Upload.Url}/{SearchReference}");
    }
}