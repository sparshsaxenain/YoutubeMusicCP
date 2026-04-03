using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;
using System.Collections.Generic;
using System;
using System.Linq;
using System.Threading;

namespace CPYTMusic;

internal sealed partial class YouTubeMusicSearchPage : DynamicListPage
{
    private const string IconPath = "Assets\\icons8-youtube-music-100.png";
    private const string HomeUrl = "https://music.youtube.com/";
    private const string ExploreUrl = "https://music.youtube.com/explore";
    private const string LibraryUrl = "https://music.youtube.com/library";
    private static readonly string[] FallbackSuggestionSuffixes = ["song", "album", "artist", "playlist"];

    private readonly YouTubeMusicSuggestionClient _suggestionClient = new();
    private CancellationTokenSource? _searchCts;
    private string _suggestionsQuery = string.Empty;
    private string[] _suggestions = [];
    private string _loadingQuery = string.Empty;
    private bool _suggestionsUnavailable;

    public YouTubeMusicSearchPage()
    {
        Icon = IconHelpers.FromRelativePath(IconPath);
        Title = "YouTube Music";
        Name = "Search";
        PlaceholderText = "Search songs, artists, albums, and playlists";
    }

    public override void UpdateSearchText(string oldSearch, string newSearch)
    {
        var query = NormalizeQuery(newSearch);
        CancelPendingSearch();

        if (string.IsNullOrWhiteSpace(query))
        {
            _suggestionsQuery = string.Empty;
            _suggestions = [];
            _loadingQuery = string.Empty;
            _suggestionsUnavailable = false;
            IsLoading = false;
            RaiseItemsChanged();
            return;
        }

        _suggestionsQuery = string.Empty;
        _suggestions = [];
        _loadingQuery = query;
        _suggestionsUnavailable = false;
        IsLoading = true;
        RaiseItemsChanged();

        var cts = new CancellationTokenSource();
        _searchCts = cts;
        _ = LoadSuggestionsAsync(query, cts.Token);
    }

    public override IListItem[] GetItems()
    {
        var query = NormalizeQuery(SearchText);
        if (string.IsNullOrWhiteSpace(query))
        {
            return
            [
                new ListItem(new OpenUrlCommand(HomeUrl))
                {
                    Title = "Open YouTube Music",
                    Subtitle = "Type in the search box to search songs, artists, albums, or playlists",
                    Section = "Browse",
                },
                new ListItem(new OpenUrlCommand(ExploreUrl))
                {
                    Title = "Open Explore",
                    Subtitle = "Browse charts, new releases, and moods",
                    Section = "Browse",
                },
                new ListItem(new OpenUrlCommand(LibraryUrl))
                {
                    Title = "Open Library",
                    Subtitle = "Jump to your saved music in the browser",
                    Section = "Browse",
                },
            ];
        }

        var items = new List<IListItem>
        {
            CreateSearchItem(
                displayQuery: $"Search YouTube Music for \"{query}\"",
                actualQuery: query,
                subtitle: "Press Enter to open results in your browser",
                section: "Search now"),
        };

        if (_loadingQuery == query && IsLoading)
        {
            items.Add(
                new ListItem(new NoOpCommand())
                {
                    Title = "Loading suggestions...",
                    Subtitle = "Fetching live suggestions from YouTube Music",
                    Section = "Suggestions",
                });

            return items.ToArray();
        }

        var seenQueries = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { query };
        if (_suggestionsQuery == query)
        {
            foreach (var suggestion in _suggestions)
            {
                if (!seenQueries.Add(suggestion))
                {
                    continue;
                }

                items.Add(
                    CreateSearchItem(
                        displayQuery: suggestion,
                        actualQuery: suggestion,
                        subtitle: "Suggested by YouTube Music",
                        section: "Suggestions"));
            }
        }

        foreach (var fallbackQuery in BuildFallbackSuggestions(query))
        {
            if (!seenQueries.Add(fallbackQuery))
            {
                continue;
            }

            items.Add(
                CreateSearchItem(
                    displayQuery: fallbackQuery,
                    actualQuery: fallbackQuery,
                    subtitle: "Quick search refinement",
                    section: "Quick suggestions"));
        }

        if (_suggestionsUnavailable)
        {
            items.Add(
                new ListItem(new NoOpCommand())
                {
                    Title = "Live suggestions are temporarily unavailable",
                    Subtitle = "The search action above still opens YouTube Music immediately",
                    Section = "Status",
                });
        }

        return items.ToArray();
    }

    private static string BuildSearchUrl(string query)
    {
        return $"https://music.youtube.com/search?q={Uri.EscapeDataString(query)}";
    }

    private static string NormalizeQuery(string? query)
    {
        return query?.Trim() ?? string.Empty;
    }

    private static IEnumerable<string> BuildFallbackSuggestions(string query)
    {
        return FallbackSuggestionSuffixes.Select(suffix => $"{query} {suffix}");
    }

    private static ListItem CreateSearchItem(string displayQuery, string actualQuery, string subtitle, string section)
    {
        return new ListItem(
            new OpenUrlCommand(BuildSearchUrl(actualQuery))
            {
                Result = CommandResult.Dismiss(),
            })
        {
            Title = displayQuery,
            Subtitle = subtitle,
            Section = section,
            TextToSuggest = actualQuery,
        };
    }

    private async System.Threading.Tasks.Task LoadSuggestionsAsync(string query, CancellationToken cancellationToken)
    {
        try
        {
            var suggestions = await _suggestionClient.GetSearchSuggestionsAsync(query, cancellationToken);
            if (cancellationToken.IsCancellationRequested)
            {
                return;
            }

            _suggestions = suggestions
                .Where(suggestion => !string.IsNullOrWhiteSpace(suggestion))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Take(6)
                .ToArray();
            _suggestionsQuery = query;
            _suggestionsUnavailable = false;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return;
        }
        catch
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return;
            }

            _suggestions = [];
            _suggestionsQuery = query;
            _suggestionsUnavailable = true;
        }
        finally
        {
            if (!cancellationToken.IsCancellationRequested && string.Equals(_loadingQuery, query, StringComparison.Ordinal))
            {
                _loadingQuery = string.Empty;
                IsLoading = false;
                RaiseItemsChanged();
            }
        }
    }

    private void CancelPendingSearch()
    {
        var previous = Interlocked.Exchange(ref _searchCts, null);
        if (previous is null)
        {
            return;
        }

        previous.Cancel();
        previous.Dispose();
    }
}
