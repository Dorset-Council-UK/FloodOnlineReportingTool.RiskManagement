using FloodOnlineReportingTool.Database.Repositories;
using FloodOnlineReportingTool.RiskManagement.Models.Order;
using FloodOnlineReportingTool.RiskManagement.Models.Search;
using FloodOnlineReportingTool.RiskManagement.Services;
using FloodOnlineReportingTool.RiskManagement.Services.SavedStates;
using GdsBlazorComponents;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Forms;
using NetTopologySuite.Geometries;
using NetTopologySuite.IO.Converters;
using System.Text.Json;

namespace FloodOnlineReportingTool.RiskManagement.Components.Pages.Search;

public partial class OptionsMap(
    ILogger<OptionsMap> logger,
    IGeoServerClient geoServerClient,
    ISavedSearchRepository savedSearchRepository,
    ISearchOptionsState searchOptionsState,
    NavigationManager navigationManager
) : IPageOrder, IAsyncDisposable
{
    public string Title { get; set; } = SearchPages.OptionsMap.Title;

    public IReadOnlyCollection<GdsBreadcrumb> Breadcrumbs { get; set; } = [
        GeneralPages.Home.ToGdsBreadcrumb(),
        SearchPages.Home.ToGdsBreadcrumb(),
        SearchPages.Options.ToGdsBreadcrumb(),
    ];

    [Parameter]
    public string? SearchReference { get; set; }
    private string PreviousPageUrl => SearchReference is null ? SearchPages.Options.Url : $"{SearchPages.Options.Url}/{SearchReference}";

    private SearchOptionsViewModel Model { get; set; } = default!;

    private EditContext EditContext = default!;
    private EditContext regionContext = default!;
    private readonly CancellationTokenSource _cts = new();
    private bool _isLoading = true;
    private bool _canEdit;

    private string _searchTerm = string.Empty;
    private bool _isSearching = false;
    private IReadOnlyCollection<string> _parishResults = [];
    private string _selectedParish = string.Empty;
    private IReadOnlyCollection<string> _wardResults = [];
    private string _selectedWard = string.Empty;
    private string _regionSearchErrorMessage = string.Empty;
    private const string GeometryUploadId = "GeometryUpload";
    private bool _isUploadingGeometry;
    private CancellationTokenSource? _searchCts;
    private ValidationMessageStore _messageStore = default!;
    private MiniMap? _miniMap;

    private Guid _wardSelectKey = Guid.NewGuid();
    private Guid _parishSelectKey = Guid.NewGuid();

    [CascadingParameter]
    private Task<AuthenticationState>? AuthenticationState { get; set; }

    protected override void OnInitialized()
    {
        // Setup model and edit context
        Model ??= new();
        EditContext = new EditContext(Model);
        EditContext.SetFieldCssClassProvider(new GdsFieldCssClassProvider());
        _messageStore = new(EditContext);

        // Reuse the same EditContext instance for all sections to keep validation state consistent
        regionContext = EditContext;
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender)
        {
            // 1. data from repository
            bool hasReferenceChanged = SearchReference is not null && !string.Equals(searchOptionsState.Options?.SearchReference, SearchReference, StringComparison.OrdinalIgnoreCase);
            if (hasReferenceChanged)
            {
                var savedSearch = await savedSearchRepository.Get(SearchReference!, _cts.Token);
                if (savedSearch is not null)
                {
                    Model.CopyFrom(savedSearch);
                    searchOptionsState.SetOptions(Model);
                }
            }

            // 2. State - for example returning from the options map page
            if (!hasReferenceChanged && searchOptionsState.Options is not null)
            {
                Model.CopyFrom(searchOptionsState.Options);
            }

            // 3. Page parameters
            Model.SearchReference = SearchReference;
            _canEdit = Model.OverrideLock || !Model.IsSavedSearchLocked;

            _isLoading = false;
            StateHasChanged();
        }
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            await _cts.CancelAsync();
            _cts.Dispose();
            
            if (_searchCts != null)
            {
                await _searchCts.CancelAsync();
                _searchCts.Dispose();
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "An unexpected error occurred while disposing {ComponentName}.", nameof(OptionsMap));
        }

        GC.SuppressFinalize(this);
    }

    private void SaveAndReturn()
    {
        searchOptionsState.SetOptions(Model);
        navigationManager.NavigateTo(PreviousPageUrl);
    }

    private async Task OnSearch()
    {
        _messageStore.Clear(EditContext.Field(nameof(Model.SearchReference)));
        EditContext.NotifyValidationStateChanged();

        if (!_canEdit)
        {
            var errorField = EditContext.Field(nameof(Model.SearchReference));
            _messageStore.Add(errorField, "This search is locked and cannot be modified");
            EditContext.NotifyValidationStateChanged();
            return;
        }

        _regionSearchErrorMessage = string.Empty;
        // Clear results if search term is too short
        if (string.IsNullOrWhiteSpace(_searchTerm) || _searchTerm.Length < 3)
        {
            _regionSearchErrorMessage = "Please enter at least 3 characters to search";
            _parishResults = [];
            _wardResults = [];
            return;
        }

        await SearchAsync(_searchTerm);
    }

    private async Task SearchAsync(string searchTerm)
    {
        // Cancel any pending search
        if (_searchCts != null)
        {
            await _searchCts.CancelAsync();
        }
        _searchCts = new CancellationTokenSource();
        
        try
        {
            _isSearching = true;
            StateHasChanged();

            var authState = await (AuthenticationState ?? throw new InvalidOperationException("Authentication state is required"));
            var user = authState.User;

            _parishResults = await geoServerClient.SearchNameAsync("parish", searchTerm, user, _searchCts.Token);
            _wardResults = await geoServerClient.SearchNameAsync("ward", searchTerm, user, _searchCts.Token);
            if(_parishResults.Count == 0 && _wardResults.Count == 0)
            {
                _regionSearchErrorMessage = $"No results could be found for {searchTerm}";
            }

            logger.LogInformation("Parish search returned {Count} results for term: {SearchTerm}",
                _parishResults.Count, searchTerm);
            logger.LogInformation("Ward search returned {Count} results for term: {SearchTerm}",
                _wardResults.Count, searchTerm);
        }
        catch (OperationCanceledException)
        {
            logger.LogDebug("Search cancelled for term");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to search for term: {SearchTerm}. Clearing parish and ward results.", searchTerm);
            _parishResults = [];
            _wardResults = [];
        }
        finally
        {
            //reset the selection key
            _parishSelectKey = Guid.NewGuid();
            _wardSelectKey = Guid.NewGuid();
            _isSearching = false;
            StateHasChanged();
        }
    }

    private async Task OnParishSelected()
    {
        var selectedParish = _selectedParish;
        if (!string.IsNullOrEmpty(selectedParish))
            await SelectRegion("parish", selectedParish);
    }

    private async Task OnWardSelected()
    {
        var selectedWard = _selectedWard;
        if (!string.IsNullOrEmpty(selectedWard))
            await SelectRegion("ward", selectedWard);
    }

    private async Task SelectRegion(string source, string selected)
    {
        logger.LogInformation("User selected {Source}: {Value}", source, selected);

        var authState = await AuthenticationState!;
        var user = authState.User;

        var geometry = await geoServerClient.GetGeometryFromSourceBySearch(source, selected, user, _cts.Token);

        if (geometry is Polygon polygon)
        {
            geometry = new MultiPolygon([polygon]);
        }

        if (geometry is MultiPolygon multiPolygon)
        {
            var merged = MergePolygon(multiPolygon);
            if (merged is not null)
                Model.ByPolygon = merged;
        }
        else if (geometry is not null)
        {
            logger.LogWarning("Geometry for {Source} {Value} is not a MultiPolygon as expected. Type: {GeometryType}",
                source, selected, geometry.GeometryType);
        }

        StateHasChanged();
    }

    private MultiPolygon? MergePolygon(MultiPolygon incoming)
    {
        const int srid = 27700;

        MultiPolygon? result;

        if (Model.ByPolygon is null)
        {
            result = incoming;
        }
        else
        {
            var unionGeom = Model.ByPolygon.Union(incoming);
            result = unionGeom switch
            {
                MultiPolygon mp => mp,
                Polygon p => new MultiPolygon([p]),
                _ => null,
            };

            if (result is null)
            {
                logger.LogWarning("Union result is unexpected geometry type: {GeometryType}", unionGeom.GeometryType);
                return null;
            }
        }

        result.SRID = srid;
        return result;
    }

    private async Task OnMapGeometryChanged(string geoJson)
    {
        UpdateGeometryValidation();

        try
        {
            var geometries = ReadPolygonGeometries(geoJson).ToList();
            if (geometries.Count == 0)
            {
                Model.ByPolygon = null;
            }
            else
            {
                var merged = geometries.Skip(1).Aggregate<Geometry, Geometry>(geometries[0], (current, next) => current.Union(next));
                Model.ByPolygon = ToMultiPolygon(merged);
            }

            await InvokeAsync(StateHasChanged);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "The map returned invalid polygon GeoJSON.");
            UpdateGeometryValidation("The geometry could not be read. Please draw or upload a Polygon or MultiPolygon.");
            await InvokeAsync(StateHasChanged);
        }
    }

    private void UpdateGeometryValidation(string? message = null)
    {
        var field = EditContext.Field(GeometryUploadId);
        _messageStore.Clear(field);
        if (!string.IsNullOrEmpty(message))
        {
            _messageStore.Add(field, message);
        }
        EditContext.NotifyValidationStateChanged();
    }

    private Task OnMapGeometryError(string message)
    {
        UpdateGeometryValidation(message);
        return InvokeAsync(StateHasChanged);
    }

    private async Task OnGeoJsonSelected(IReadOnlyList<IBrowserFile>? files)
    {
        UpdateGeometryValidation();
        if (!_canEdit || _miniMap is null || files is null || files.Count == 0)
        {
            return;
        }

        if (files.Count > 1)
        {
            UpdateGeometryValidation("Please select one GeoJSON file at a time.");
            await InvokeAsync(StateHasChanged);
            return;
        }

        var file = files[0];
        _isUploadingGeometry = true;
        await InvokeAsync(StateHasChanged);

        try
        {
            await using var stream = file.OpenReadStream(5 * 1024 * 1024, _cts.Token);
            using var reader = new StreamReader(stream);
            await _miniMap.ImportGeoJsonAsync(await reader.ReadToEndAsync(_cts.Token));
        }
        catch (IOException ex)
        {
            logger.LogWarning(ex, "Unable to read uploaded geometry file {FileName}.", file.Name);
            UpdateGeometryValidation("The GeoJSON file could not be read.");
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unable to import uploaded geometry file {FileName}.", file.Name);
            UpdateGeometryValidation("The GeoJSON file could not be imported.");
        }
        finally
        {
            _isUploadingGeometry = false;
            await InvokeAsync(StateHasChanged);
        }
    }

    private static readonly JsonSerializerOptions GeoJsonSerializerOptions = new()
    {
        Converters = { new GeoJsonConverterFactory() },
    };

    private static IEnumerable<Geometry> ReadPolygonGeometries(string geoJson)
    {
        using var document = JsonDocument.Parse(geoJson);
        var root = document.RootElement;

        IEnumerable<JsonElement> geometryElements = root.GetProperty("type").GetString() switch
        {
            "FeatureCollection" => root.GetProperty("features").EnumerateArray()
                .Select(feature => feature.GetProperty("geometry")),
            "Feature" => [root.GetProperty("geometry")],
            _ => [root],
        };

        foreach (var element in geometryElements)
        {
            var geometry = JsonSerializer.Deserialize<Geometry>(element.GetRawText(), GeoJsonSerializerOptions)
                ?? throw new FormatException("The GeoJSON geometry is empty.");
            if (geometry is Polygon polygon)
            {
                yield return polygon;
            }
            else if (geometry is MultiPolygon multiPolygon)
            {
                foreach (var part in multiPolygon.Geometries.OfType<Polygon>())
                {
                    yield return part;
                }
            }
            else
            {
                throw new FormatException("Only Polygon and MultiPolygon geometries are supported.");
            }
        }
    }

    private static MultiPolygon ToMultiPolygon(Geometry geometry)
    {
        var result = geometry switch
        {
            Polygon polygon => new MultiPolygon([polygon]),
            MultiPolygon multiPolygon => multiPolygon,
            GeometryCollection collection => new MultiPolygon([.. collection.Geometries.OfType<Polygon>()]),
            _ => throw new FormatException("The dissolved geometry is not polygonal."),
        };

        result.SRID = 27700;
        return result;
    }

    private void ResetGeom()
    {
        Model.ByPolygon = null;
        UpdateGeometryValidation();
    }

}