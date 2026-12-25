namespace Akarui.Shared.Speech;

/// <summary>
/// The engine names a word it wants said by its reading and its spelling, "かみ|神", because words read
/// alike may differ in pitch (engine/core/speech.ts).
/// </summary>
public static class SpeechName
{
    private const char SpellingMark = '|';

    /// <summary>What a voice of the computer is given to read: "かみ".</summary>
    public static string ReadingOf(string speech) => speech.Split(SpellingMark)[0];
}
