using System.Runtime.InteropServices.WindowsRuntime;
using Akarui.Shared;
using Windows.Media.Core;
using Windows.Media.Playback;
using Windows.Storage.Streams;

namespace Akarui.Windows.Services;

/// <summary>Plays the answer tones of <see cref="EffectSounds"/> as sound effects.</summary>
public sealed class SoundEffects : IDisposable
{
    private readonly MediaPlayer player = new();

    public SoundEffects()
    {
        player.AudioCategory = MediaPlayerAudioCategory.SoundEffects;
    }

    /// <summary>Plays "correct" or "missed", the effect names the engine sends with its feedback.</summary>
    public async Task PlayAsync(string effectName)
    {
        var sound = EffectSounds.ForEffect(effectName);
        var stream = new InMemoryRandomAccessStream();
        await stream.WriteAsync(sound.AsBuffer());
        stream.Seek(0);
        player.Source = MediaSource.CreateFromStream(stream, "audio/wav");
        player.Play();
    }

    public void Dispose() => player.Dispose();
}
