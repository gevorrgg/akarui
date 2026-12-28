using System.Collections.ObjectModel;
using Akarui.Shared.Protocol;

namespace Akarui.Shared;

/// <summary>A null top means to align the current lesson in the upper third instead of restoring a pixel offset.</summary>
public sealed record LessonViewport(ObservableCollection<LessonListRow> Rows, int Index, double? Top)
{
    public double TargetTop(double height) => Top ?? height / 3;
}

/// <summary>Local browsing state. Keep only an ID and offset for the library and latest query in each tab.</summary>
public sealed class LessonNavigation
{
    public static IReadOnlyList<Choice> Categories { get; } =
        [new(AkaruiJson.ToElement("path"), "My Path"), .. BrowseState.ScriptChoices];

    public string Category { get; set; } = "path";
    public string Search
    {
        get => searches.GetValueOrDefault(Category, "");
        set => searches[Category] = value;
    }

    private sealed record Anchor(string Query, string Id, double Top, string? Following);
    private readonly Dictionary<string, string> searches = [];
    private readonly Dictionary<int, bool> sessionChoices = [];
    private readonly Dictionary<(string Category, bool Searching), Anchor> positions = [];

    /// <summary>Only explicit disclosure choices are written to the device's existing local preferences.</summary>
    public DevicePreferences SaveExpansion(DeckLibrary page, LessonListRow heading, DevicePreferences preferences)
    {
        var key = LessonListRow.PreferenceKey(page.Script, heading.Section!.Level);
        sessionChoices[key] = heading.IsExpanded;
        return preferences with { PathExpansion = new(preferences.PathExpansion) { [key] = heading.IsExpanded } };
    }

    /// <summary>Remember the actual first visible row, not a proportional estimate of the whole list.</summary>
    public void Remember(DeckLibrary page, string firstId, double top, string? visibleCurrent)
    {
        positions[(page.Script, page.Search.Length > 0)] = new(page.Search, firstId, top, visibleCurrent);
    }

    /// <summary>
    /// A new session opens at Learn. Follow real advances only when the previous current lesson
    /// was still on screen. Searching and resizing do not change the underlying library anchor.
    /// </summary>
    public LessonViewport Prepare(DeckLibrary page, DevicePreferences preferences)
    {
        positions.TryGetValue((page.Script, page.Search.Length > 0), out var previous);
        if (previous?.Query != page.Search) previous = null;
        var active = page.Levels?.FirstOrDefault(section => section.IsCurrent)?.Decks.FirstOrDefault(lesson => lesson.IsCurrent);
        var follow = page.IsPath && page.Results is null
            && (previous is null || (previous.Following is not null && active is not null && active.Id != previous.Following));
        var expansion = new Dictionary<int, bool>(preferences.PathExpansion);
        foreach (var (key, value) in sessionChoices) expansion[key] = value;
        var rows = LessonListRow.ForLibrary(page, page.InitialLevel(preferences.DecksLevel), expansion, follow);
        foreach (var row in rows)
        {
            if (row.Section is { } section)
            {
                sessionChoices[LessonListRow.PreferenceKey(page.Script, section.Level)] = row.IsExpanded;
            }
        }
        if (follow) return new(rows, LessonListRow.CurrentIndex(rows), null);
        if (previous is not null)
        {
            for (var index = 0; index < rows.Count; index++)
            {
                if (rows[index].Id == previous.Id) return new(rows, index, previous.Top);
            }
        }
        return new(rows, 0, 0);
    }
}
