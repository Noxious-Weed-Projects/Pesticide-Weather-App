using System.Text;
using PesticideWeatherApp.Domain;

namespace PesticideWeatherApp.Application;

/// <summary>Finds United States places by name.</summary>
public interface IPlaceSearch
{
    /// <summary>Places matching the text, best match first. Empty when the text is too short or nothing matches.</summary>
    Task<IReadOnlyList<Place>> SearchAsync(string? query, int maximum);
}

/// <summary>Searches the place list bundled with the app. The list is read once, on first use, off the calling thread.</summary>
public sealed class PlaceSearch(Func<Task<Stream>> openPlaceList) : IPlaceSearch
{
    private readonly object gate = new();
    private Task<PlaceIndex>? index;

    public async Task<IReadOnlyList<Place>> SearchAsync(string? query, int maximum)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return [];
        }

        var places = await GetIndexAsync();
        return await Task.Run(() => places.Search(query, maximum));
    }

    private Task<PlaceIndex> GetIndexAsync()
    {
        lock (gate)
        {
            // A failed load is not kept, so the next search tries again.
            if (index is null || index.IsFaulted || index.IsCanceled)
            {
                index = Task.Run(LoadAsync);
            }

            return index;
        }
    }

    private async Task<PlaceIndex> LoadAsync()
    {
        await using var stream = await openPlaceList();
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return PlaceIndex.Parse(new StringReader(await reader.ReadToEndAsync()));
    }
}
