using Akarui.Shared.Protocol;

namespace Akarui.Shared.Speech;

/// <summary>One entry of the voice menu: the value saved in the settings and the name shown.</summary>
public sealed record VoiceMenuEntry(string Value, string Label);

/// <summary>
/// The entries of the voice setting's menu, the same on Linux and Windows: the app's natural voices that
/// this build has (female and male, named by the engine), then the computer's Japanese voices.
/// </summary>
public static class VoiceMenu
{
    /// <param name="recordedVoices">The recorded voices the engine offers, the default first.</param>
    /// <param name="recordedVoicesInThisBuild">The recorded voices whose files are next to the app.</param>
    /// <param name="computerVoices">The names of the computer's Japanese voices.</param>
    public static List<VoiceMenuEntry> List(IReadOnlyList<Choice> recordedVoices, IReadOnlyList<string> recordedVoicesInThisBuild, IReadOnlyList<string> computerVoices)
    {
        var naturalVoices = recordedVoices
            .Where(voice => recordedVoicesInThisBuild.Contains(voice.ValueText))
            .Select(voice => new VoiceMenuEntry(voice.ValueText, voice.Label))
            .ToList();

        // Without the speech pack the default value means the computer's best voice.
        var hasNoNaturalVoice = naturalVoices.Count == 0 && recordedVoices.Count > 0;
        if (hasNoNaturalVoice)
        {
            naturalVoices.Add(new VoiceMenuEntry(recordedVoices[0].ValueText, "Automatic"));
        }

        var otherVoices = computerVoices.Select(name => new VoiceMenuEntry(name, name));

        return [.. naturalVoices, .. otherVoices];
    }

    /// <summary>Where the saved voice is in the menu; the first entry when it is not there any more.</summary>
    public static int IndexOf(IReadOnlyList<VoiceMenuEntry> entries, string savedVoice)
    {
        var index = entries.ToList().FindIndex(entry => entry.Value == savedVoice);

        return Math.Max(0, index);
    }
}
