using Akarui.Shared;

namespace Akarui.Linux.Services;

/// <summary>Plays the answer tones of <see cref="EffectSounds"/> through GTK's media support.</summary>
public sealed class SoundEffects : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), $"akarui-effects-{Environment.ProcessId}");
    private Gtk.MediaFile? player;

    public void Play(string effectName)
    {
        try
        {
            var filePath = WriteEffectFile(effectName);
            player = Gtk.MediaFile.NewForFilename(filePath);
            player.Play();
        }
        catch (IOException error)
        {
            Console.Error.WriteLine($"Sound effect failed: {error.Message}");
        }
    }

    private string WriteEffectFile(string effectName)
    {
        Directory.CreateDirectory(folder);
        var filePath = Path.Combine(folder, effectName + ".wav");

        if (!File.Exists(filePath))
        {
            File.WriteAllBytes(filePath, EffectSounds.ForEffect(effectName));
        }

        return filePath;
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(folder, recursive: true);
        }
        catch (IOException)
        {
            // Temporary files; the system cleans them up later.
        }
    }
}
