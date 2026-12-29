using System.Collections.ObjectModel;
using Akarui.Shared.Protocol;

namespace Akarui.Shared;

/// <summary>One row in either native virtual list. A heading owns no rendered children.</summary>
public sealed class LessonListRow(string title, DeckSummary? deck = null, DeckLevel? section = null, bool expanded = false)
{
    public string Title { get; } = title;
    public DeckSummary? Deck { get; } = deck;
    public DeckLevel? Section { get; } = section;
    public bool IsExpanded { get; private set; } = expanded;
    private string? TopicStartId { get; init; }
    public bool IsTopic => TopicStartId is not null;
    public string Id => Deck is { } lesson ? "lesson:" + lesson.Id
        : Section is { } group ? $"section:{group.Level}"
        : IsTopic ? "topic:" + TopicStartId : "search";
    public string DisclosureLabel => $"{(IsExpanded ? "Collapse" : "Expand")} {Title}";

    /// <summary>Keep old My Path keys intact. An alphabet's Basic and Combined belong only to that alphabet.</summary>
    public static int PreferenceKey(string script, int level)
    {
        var category = script switch { "kanji" => 1, "hiragana" => 2, "katakana" => 3, "words" => 4, _ => 0 };
        return 10000 * category + level;
    }

    public static ObservableCollection<LessonListRow> ForLibrary(DeckLibrary library, int preferredLevel,
        IReadOnlyDictionary<int, bool> expansion, bool revealCurrent = false)
    {
        var rows = new ObservableCollection<LessonListRow>();
        if (library.Results is { } results)
        {
            // Search is deliberately independent of disclosure buttons, including in closed sections.
            rows.Add(new(results.Count > 0 ? "Lessons" : "No Lessons Found"));
            foreach (var lesson in results) rows.Add(new(lesson.Name, lesson));
            return rows;
        }

        if (library.Custom is { Count: > 0 } custom)
        {
            var count = custom.Count == 1 ? "1 lesson" : $"{custom.Count} lessons";
            AddSection(new(-1, "My Lessons", custom, ProgressText: count), true);
        }
        foreach (var section in library.Levels ?? [])
        {
            var isFirst = section == library.Levels![0];
            var open = library.IsPath ? section.IsCurrent : library.IsKana || (library.Script == "words" ? isFirst : section.Level == preferredLevel);
            AddSection(section, open);
        }
        return rows;

        void AddSection(DeckLevel group, bool defaultOpen)
        {
            var key = PreferenceKey(library.Script, group.Level);
            var expanded = (revealCurrent && group.IsCurrent) || expansion.GetValueOrDefault(key, defaultOpen);
            rows.Add(new(group.Name, section: group, expanded: expanded));
            if (expanded)
            {
                foreach (var row in ExpandedRows(group)) rows.Add(row);
            }
        }
    }

    /// <summary>Topics are static labels in the same flat list, not another disclosure level.
    /// Use the first lesson as the anchor since a topic name can recur at several stages.</summary>
    private static IEnumerable<LessonListRow> ExpandedRows(DeckLevel group)
    {
        foreach (var lesson in group.Decks)
        {
            if (lesson.TopicHeading is { Length: > 0 } title)
            {
                yield return new(title) { TopicStartId = lesson.Id };
            }
            yield return new(lesson.Name, lesson);
        }
    }

    /// <summary>While the section animates, only the first viewport can be seen below the heading.
    /// Use the same rows and topic boundaries as the final list, never thousands of native widgets.</summary>
    public IReadOnlyList<LessonListRow> VisiblePrefix(double viewportHeight)
    {
        const int MinimumRowHeight = 36;
        var limit = 2 + (int)Math.Ceiling(Math.Max(0, viewportHeight) / MinimumRowHeight);
        return Section is null ? [] : ExpandedRows(Section).Take(limit).ToList();
    }

    /// <summary>Publish the user's intent immediately. Native controls can reverse an in-flight
    /// disclosure before putting the final rows into the virtual list.</summary>
    public void ChangeDisclosure()
    {
        if (Section is null) throw new InvalidOperationException("Only headings disclose lessons.");
        IsExpanded = !IsExpanded;
    }

    public (int First, int Count) Toggle(ObservableCollection<LessonListRow> rows)
    {
        ChangeDisclosure();
        return ApplyDisclosure(rows);
    }

    /// <summary>Reconcile only this section. Repeated completion callbacks cannot duplicate rows.</summary>
    public (int First, int Count) ApplyDisclosure(ObservableCollection<LessonListRow> rows)
    {
        if (Section is null) throw new InvalidOperationException("Only headings disclose lessons.");
        var first = rows.IndexOf(this) + 1;
        if (first == 0) throw new InvalidOperationException("The section is no longer on this page.");
        var hasRows = first < rows.Count && rows[first].Section is null;
        if (hasRows == IsExpanded) return (first, 0);
        var previousCount = rows.Count;
        if (IsExpanded)
        {
            var insertion = first;
            foreach (var row in ExpandedRows(Section)) rows.Insert(insertion++, row);
        }
        else
        {
            while (first < rows.Count && rows[first].Section is null) rows.RemoveAt(first);
        }
        return (first, Math.Abs(rows.Count - previousCount));
    }

    /// <summary>The current row may be hidden by an explicit choice; reveal its heading instead.</summary>
    public static int CurrentIndex(IReadOnlyList<LessonListRow> rows)
    {
        var header = 0;
        for (var index = 0; index < rows.Count; index++)
        {
            if (rows[index].Deck?.IsCurrent == true) return index;
            if (rows[index].Section?.IsCurrent == true) header = index;
        }
        return header;
    }
}
