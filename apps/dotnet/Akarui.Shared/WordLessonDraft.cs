using Akarui.Shared.Protocol;

namespace Akarui.Shared;

/// <summary>
/// A dialog-local, ordered selection of dictionary references. Nothing is persisted until Save.
/// A change to the selection never resets the dictionary search or its current page.
/// </summary>
public sealed class WordLessonDraft(EngineConnection engine, DeckDetail? existing = null)
{
    private readonly CardBrowser browser = new(engine);
    private readonly List<CollectionEntry> selected = (existing?.Words ?? [])
        .Select(FromPresentation).ToList();

    public IReadOnlyList<CollectionEntry> Selected => selected;
    public int Offset => browser.Offset;
    public BrowseState? Results { get; private set; }

    public static CollectionEntry FromPresentation(WordPresentation word) =>
        new(word.Text, word.Reading, word.Meaning,
            word.Mark ?? throw new InvalidOperationException("Missing word identity."), "", word.Strength, word.IsIntroduced);

    /// <summary>Search, pagination and returning to the original order do not create unsaved edits.</summary>
    public bool HasChanges(string name, string description) =>
        name != (existing?.Name ?? "") || description != (existing?.Description ?? "") ||
        !selected.Select(word => word.Mark.Id).SequenceEqual(existing?.WordIds ?? []);

    public bool Contains(CollectionEntry choice) => selected.Any(word => word.Mark.Id == choice.Mark.Id);

    public void Add(CollectionEntry choice)
    {
        if (!Contains(choice))
        {
            selected.Add(choice);
        }
    }

    public void Remove(CollectionEntry choice) => selected.Remove(choice);

    public void Move(CollectionEntry choice, int step)
    {
        var index = selected.IndexOf(choice);
        var target = index + step;
        if (index >= 0 && target >= 0 && target < selected.Count)
        {
            selected.RemoveAt(index);
            selected.Insert(target, choice);
        }
    }

    public async Task<bool> FindAsync(string query, int offset = 0, bool typing = false)
    {
        var selection = new ExamCategory("words", 5, "all", query.Trim());
        if (await browser.LoadAsync(selection, typing, offset) is not { } page)
        {
            return false;
        }

        Results = page;
        return true;
    }

    public void CancelSearch() => browser.Invalidate();

    public Task<DeckDetail> SaveAsync(string name, string description)
    {
        var wordIds = selected.Select(word => word.Mark.Id).ToArray();
        return existing is null
            ? engine.SendAsync<DeckDetail>("deck.create", new { name, description, script = "words", wordIds })
            : engine.SendAsync<DeckDetail>("deck.save", new { existing.Id, name, description, script = "words", wordIds });
    }
}
