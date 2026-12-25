namespace Akarui.Shared.Speech;

/// <summary>
/// The app's own voices, one speech pack each (npm run speech). A pack is opened when its voice first
/// speaks, so the voice that is not chosen costs nothing.
/// </summary>
public sealed class RecordedVoices : IDisposable
{
    /// <summary>The voices of the setting "sound.voice".</summary>
    private static readonly string[] Names = ["female", "male"];

    private readonly Dictionary<string, RecordedSpeech?> packs = [];

    /// <summary>Whether any of the voices is in the app: a build without npm run speech has none.</summary>
    public bool IsAny => Names.Any(name => Find(name) is not null);

    /// <summary>The chosen voice when it is in the app and has recorded the phrase, else null.</summary>
    public RecordedSpeech? FindFor(string voice, string speech) => Find(voice) is { } pack && pack.CanSay(speech) ? pack : null;

    private RecordedSpeech? Find(string voice)
    {
        if (!packs.TryGetValue(voice, out var pack))
        {
            pack = RecordedSpeech.OpenBundled(voice);
            packs[voice] = pack;
        }

        return pack;
    }

    public void Dispose()
    {
        foreach (var pack in packs.Values)
        {
            pack?.Dispose();
        }
    }
}
