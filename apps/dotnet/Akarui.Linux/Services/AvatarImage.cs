using System.Runtime.InteropServices;

namespace Akarui.Linux.Services;

/// <summary>One decoded texture shared by Profile and its sidebar row.
/// The editor uses its own cache, so Cancel leaves the active picture alone.</summary>
public sealed class AvatarImage
{
    private string? encoded;
    private Task<Gdk.Texture?>? loading;

    public Adw.Avatar Create(string name, string? picture, int size)
    {
        var avatar = Adw.Avatar.New(size, name, true);
        avatar.SetValign(Gtk.Align.Center);
        if (picture is null) return avatar;

        if (encoded != picture || loading is null)
        {
            encoded = picture;
            loading = Task.Run(() => Decode(picture));
        }

        _ = DisplayAsync(avatar, loading);
        return avatar;
    }

    private static async Task DisplayAsync(Adw.Avatar avatar, Task<Gdk.Texture?> texture)
    {
        if (await texture is { } image) avatar.SetCustomImage(image);
    }

    private static Gdk.Texture? Decode(string picture)
    {
        try
        {
            using var bytes = GLib.Bytes.New(Convert.FromBase64String(picture));
            return Gdk.Texture.NewFromBytes(bytes);
        }
        catch (Exception error) when (error is GLib.GException or FormatException)
        {
            // An invalid thumbnail should not make the profile inaccessible.
            return null;
        }
    }

    /// <summary>Use the desktop portal to grant access to one file, never an entire photos folder.</summary>
    public static async Task<string?> ChoosePhotoAsync(Gtk.Window parent)
    {
        var filter = Gtk.FileFilter.New();
        filter.SetName("Photos");
        filter.AddMimeType("image/jpeg");
        filter.AddMimeType("image/png");
        var choices = Gio.ListStore.New(Gtk.FileFilter.GetGType());
        choices.Append(filter);
        var dialog = Gtk.FileDialog.New();
        dialog.SetTitle("Change Photo");
        dialog.SetFilters(choices);

        string? path;
        try
        {
            path = (await dialog.OpenAsync(parent))?.GetPath();
        }
        catch (GLib.GException)
        {
            return null;
        }

        return path is null ? null : await Task.Run(() => MakePortrait(path));
    }

    /// <summary>Orient, centre-crop and resize off the GTK thread. Re-encode without EXIF metadata
    /// and keep the original file outside the app. AdwAvatar clips the square to a circle.</summary>
    private static string MakePortrait(string path)
    {
        const int size = 256;
        using var scaled = GdkPixbuf.Pixbuf.NewFromFileAtScale(path, 1024, 1024, true)
            ?? throw new IOException("Could not read this picture.");
        using var source = scaled.ApplyEmbeddedOrientation()
            ?? throw new IOException("Could not orient this picture.");
        int width = source.GetWidth(), height = source.GetHeight();
        var edge = Math.Min(width, height);
        using var crop = source.NewSubpixbuf((width - edge) / 2, (height - edge) / 2, edge, edge);
        using var portrait = crop.ScaleSimple(size, size, GdkPixbuf.InterpType.Bilinear)
            ?? throw new IOException("Could not resize this picture.");
        using var stream = Gio.MemoryOutputStream.NewResizable();
        portrait.SaveToStreamv(stream, "jpeg", ["quality"], ["85"], null);
        stream.Close(null);
        var pixels = new byte[checked((int)stream.GetDataSize())];
        Marshal.Copy(stream.GetData(), pixels, 0, pixels.Length);
        return Convert.ToBase64String(pixels);
    }
}
