using System.Text.Json;

namespace MusashiWms.Api.Services;

public sealed class ExternalApiCollection
{
    public required string Name { get; init; }
    public required IReadOnlyList<string> Columns { get; init; }
    public required IReadOnlyList<JsonElement> Rows { get; init; }
    public int Count => Rows.Count;
}

public sealed class ExternalApiDataStore
{
    private IReadOnlyList<ExternalApiCollection> _collections = [];

    public bool Loaded { get; private set; }
    public string? Error { get; private set; }
    public IReadOnlyList<ExternalApiCollection> Collections => _collections;

    public void SetLoaded(IEnumerable<ExternalApiCollection> collections)
    {
        _collections = collections.ToList();
        Loaded = true;
        Error = null;
    }

    public void SetFailed(string error)
    {
        // Keep the last successful snapshot available if a refresh fails.
        Error = error;
    }

    public void SetImportFailed(string error)
    {
        Error = error;
    }

    public void SetDisabled()
    {
        _collections = [];
        Loaded = false;
        Error = "External Database API tidak aktif.";
    }
}
