namespace Akarui.Shared.Speech;

/// <summary>
/// The app's natural voices (female and male): the speech pack's pairs of files next to the app, in its
/// Speech folder, akarui-speech-&lt;voice&gt;.caf and akarui-speech-&lt;voice&gt;-index.json, where
/// &lt;voice&gt; is the voice's value in the settings. Each voice is opened the first time it is asked
/// for, so that only the voices in use take memory. Shared by the Linux and Windows apps.
/// </summary>
public sealed class RecordedVoices : IDisposable
{
    private const string FilePrefix = "akarui-speech-";
    private const string IndexSuffix = "-index.json";

    private readonly string folder;
    private readonly Dictionary<string, RecordedSpeech?> openedVoices = [];
    private readonly Lock gate = new();

    /// <param name="folder">Where the pack is; the app's Speech folder when not given.</param>
    public RecordedVoices(string? folder = null)
    {
        this.folder = folder ?? Path.Combine(AppContext.BaseDirectory, "Speech");
        Names = FindVoiceNames(this.folder);
    }

    /// <summary>The voices in this build, by their value in the settings, sorted.</summary>
    public IReadOnlyList<string> Names { get; }

    public bool IsEmpty => Names.Count == 0;

    /// <summary>
    /// The voice of that name, or another one of the pack when this build does not have it (an earlier
    /// setting, or a voice of the computer since removed); null without a pack.
    /// </summary>
    public RecordedSpeech? Find(string voiceName)
    {
        var name = Names.Contains(voiceName) ? voiceName : Names.FirstOrDefault();

        return name is null ? null : Open(name);
    }

    private RecordedSpeech? Open(string name)
    {
        lock (gate)
        {
            if (!openedVoices.TryGetValue(name, out var voice))
            {
                voice = RecordedSpeech.Open(Path.Combine(folder, $"{FilePrefix}{name}.caf"), Path.Combine(folder, $"{FilePrefix}{name}{IndexSuffix}"), name);
                openedVoices[name] = voice;
            }

            return voice;
        }
    }

    /// <summary>Each index file with its recording beside it is one voice.</summary>
    private static List<string> FindVoiceNames(string folder)
    {
        if (!Directory.Exists(folder))
        {
            return [];
        }

        var names = Directory.EnumerateFiles(folder, $"{FilePrefix}*{IndexSuffix}")
            .Select(path => Path.GetFileName(path)[FilePrefix.Length..^IndexSuffix.Length])
            .Where(name => name.Length > 0 && File.Exists(Path.Combine(folder, $"{FilePrefix}{name}.caf")))
            .Order(StringComparer.Ordinal)
            .ToList();

        return names;
    }

    public void Dispose()
    {
        lock (gate)
        {
            foreach (var voice in openedVoices.Values)
            {
                voice?.Dispose();
            }

            openedVoices.Clear();
        }
    }
}
