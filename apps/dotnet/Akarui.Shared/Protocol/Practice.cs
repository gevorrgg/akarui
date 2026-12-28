namespace Akarui.Shared.Protocol;

/// <summary>Available shortcuts come from the engine, independently of exercise ratings.</summary>
public sealed record Practice(string Id, string Name, bool Available)
{
    public string IconCategory => Id switch
    {
        "characters" => "recognition",
        "words" => "vocabulary",
        "handwriting" => "writing",
        "listening" => "listening",
        "difficult" or "difficult-characters" or "difficult-words" => "recall",
        "saved-characters" => "recognition",
        "saved-words" => "vocabulary",
        _ => "structure",
    };
}

public sealed record PracticeLibrary(
    IReadOnlyList<Practice> Pinned, IReadOnlyList<Practice> Choices, IReadOnlyList<Practice> Defaults);

/// <summary>A local draft. Drag and keyboard move commands use the same order, including unavailable pins.</summary>
public sealed class PracticePins(PracticeLibrary library)
{
    private readonly List<Practice> pinned = [.. library.Pinned];

    public IReadOnlyList<Practice> Pinned => pinned;
    public IEnumerable<Practice> Available => library.Choices.Where(choice =>
        choice.Available && !pinned.Any(pin => pin.Id == choice.Id));
    public bool IsDefault => pinned.Select(pin => pin.Id).SequenceEqual(library.Defaults.Select(pin => pin.Id));

    /// <summary>The current shortcut remains checked even if speech is temporarily unavailable.</summary>
    public IEnumerable<Practice> ChoicesFor(int index) => library.Choices.Where(choice =>
        choice.Id == pinned[index].Id || (choice.Available && !pinned.Any(pin => pin.Id == choice.Id)));

    public string[] Ids => pinned.Select(pin => pin.Id).ToArray();

    /// <summary>Only replace the selected slot, using a choice not already on the draft.</summary>
    public void Replace(int index, Practice choice)
    {
        if (index >= 0 && index < pinned.Count && Available.Contains(choice))
        {
            pinned[index] = choice;
        }
    }

    /// <summary>Preview the engine defaults locally; Cancel still discards this edit.</summary>
    public void RestoreDefaults()
    {
        pinned.Clear();
        pinned.AddRange(library.Defaults);
    }

    public void Move(string id, int index)
    {
        var source = pinned.FindIndex(pin => pin.Id == id);

        if (source < 0 || index < 0 || index >= pinned.Count || source == index)
        {
            return;
        }

        var moved = pinned[source];
        pinned.RemoveAt(source);
        pinned.Insert(index, moved);
    }
}

public sealed record SelectedWords(IReadOnlyList<string> Words);
