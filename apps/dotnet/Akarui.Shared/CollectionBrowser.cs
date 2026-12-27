using Akarui.Shared.Protocol;

namespace Akarui.Shared;

/// <summary>
/// Cards and Exercises share the same paged reader. The engine alone decides membership,
/// ordering and practice eligibility. A stale search may never replace or launch a newer one.
/// </summary>
public sealed class CollectionBrowser(EngineConnection engine, bool difficultOnly)
{
    private const int PageSize = 32;
    public int Revision { get; private set; }

    public static IReadOnlyList<Choice> Kinds { get; } =
    [
        new(AkaruiJson.ToElement("character"), "Characters"),
        new(AkaruiJson.ToElement("word"), "Words"),
    ];

    public IReadOnlyList<Choice> Filters { get; } = difficultOnly
        ? [new(AkaruiJson.ToElement("difficult"), "All difficult"),
           new(AkaruiJson.ToElement("marked"), "Marked by you"),
           new(AkaruiJson.ToElement("missed"), "Frequently missed")]
        : [new(AkaruiJson.ToElement("all"), "All"),
           new(AkaruiJson.ToElement("saved"), "Saved"),
           new(AkaruiJson.ToElement("difficult"), "Difficult")];

    public string Kind { get; set; } = difficultOnly ? "character" : "word";
    public int FilterIndex { get; set; }
    public string Search { get; set; } = "";
    public int Offset { get; private set; }
    public SessionFocus? Practice { get; private set; }
    public bool ShowsWords => Kind == "word";
    public bool HasMembershipFilter => Filters[FilterIndex].ValueText != "all";
    public string DifficultShortcut => ShowsWords ? "difficult-words" : "difficult-characters";

    /// <summary>Resolve a collection row by dictionary identity, never by its translation.</summary>
    public Task<WordPresentation> GetWordAsync(CollectionEntry entry) =>
        engine.SendAsync<WordPresentation>("word.detail", new { id = entry.Mark.Id });

    public async Task<CardCollection?> LoadAsync(int offset = 0, bool afterTyping = false)
    {
        var request = ++Revision;
        Practice = null;
        if (afterTyping)
        {
            await Task.Delay(180);
        }

        if (request != Revision)
        {
            return null;
        }

        var filter = Filters[FilterIndex].ValueText;
        var search = Search.Trim();
        var page = await engine.SendAsync<CardCollection>("collections",
            new { kind = Kind, filter, search, offset, limit = PageSize });
        if (request != Revision)
        {
            return null;
        }

        if (offset > 0 && page.Entries.Count == 0)
        {
            // Removing the last entry on a page takes us back to the last non-empty page.
            return await LoadAsync(Math.Max(0, (page.Total - 1) / PageSize * PageSize));
        }

        Offset = offset;
        if (page.QuickId is { Length: > 0 } quickId && page.Total > 0)
        {
            Practice = new SessionFocus(QuickId: quickId, Search: search);
        }

        return page;
    }

    public int PreviousOffset => Math.Max(0, Offset - PageSize);

    public static string Subtitle(CollectionEntry entry) =>
        string.Join(" · ", new[] { entry.Reading, entry.Meaning, entry.MissText }.Where(part => !string.IsNullOrWhiteSpace(part)));
}
