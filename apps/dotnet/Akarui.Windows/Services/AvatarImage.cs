using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Graphics.Imaging;
using Windows.Storage;
using Windows.Storage.Pickers;
using Windows.Storage.Streams;

namespace Akarui.Windows.Services;

/// <summary>Share a decoded image between the sidebar and Profile. Draft photographs
/// have a separate, short-lived cache. Only the visual control belongs to a particular row.</summary>
public sealed class AvatarImage
{
    private string? encoded;
    private Task<BitmapImage?>? loading;

    public PersonPicture Create(string name, string? picture, double size)
    {
        var avatar = new PersonPicture { DisplayName = name, Height = size, Width = size };
        if (picture is null) return avatar;

        if (encoded != picture || loading is null)
        {
            encoded = picture;
            loading = DecodeAsync(picture);
        }

        _ = DisplayAsync(avatar, loading);
        return avatar;
    }

    private static async Task DisplayAsync(PersonPicture avatar, Task<BitmapImage?> image)
    {
        if (await image is { } photo) avatar.ProfilePicture = photo;
    }

    private static async Task<BitmapImage?> DecodeAsync(string picture)
    {
        try
        {
            var bytes = await Task.Run(() => Convert.FromBase64String(picture));
            using var stream = new InMemoryRandomAccessStream();
            await stream.WriteAsync(bytes.AsBuffer());
            stream.Seek(0);
            var image = new BitmapImage { DecodePixelWidth = 256 };
            await image.SetSourceAsync(stream);
            return image;
        }
        catch (Exception)
        {
            // A damaged thumbnail must not stop the learner from opening and editing their profile.
            return null;
        }
    }

    /// <summary>Request just one file. Cancellation leaves the draft image unchanged.</summary>
    public static async Task<string?> ChoosePhotoAsync(nint window)
    {
        var picker = new FileOpenPicker();
        picker.FileTypeFilter.Add(".jpg");
        picker.FileTypeFilter.Add(".jpeg");
        picker.FileTypeFilter.Add(".png");
        WinRT.Interop.InitializeWithWindow.Initialize(picker, window);
        var file = await picker.PickSingleFileAsync();
        return file is null ? null : await Task.Run(() => MakePortraitAsync(file));
    }

    /// <summary>Decode the oriented centre square at thumbnail resolution, without copying original
    /// metadata. PersonPicture supplies the circular clip at every display size.</summary>
    private static async Task<string> MakePortraitAsync(StorageFile file)
    {
        const uint size = 256;
        using var stream = await file.OpenReadAsync();
        var decoder = await BitmapDecoder.CreateAsync(stream);
        var width = decoder.OrientedPixelWidth;
        var height = decoder.OrientedPixelHeight;
        var scale = (double)size / Math.Min(width, height);
        var scaledWidth = Math.Max(size, (uint)Math.Round(width * scale));
        var scaledHeight = Math.Max(size, (uint)Math.Round(height * scale));
        var rotated = decoder.PixelWidth != width;
        var transform = new BitmapTransform
        {
            ScaledWidth = rotated ? scaledHeight : scaledWidth,
            ScaledHeight = rotated ? scaledWidth : scaledHeight,
            Bounds = new BitmapBounds { X = (scaledWidth - size) / 2, Y = (scaledHeight - size) / 2, Width = size, Height = size },
            InterpolationMode = BitmapInterpolationMode.Fant,
        };
        var pixels = await decoder.GetPixelDataAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore, transform,
            ExifOrientationMode.RespectExifOrientation, ColorManagementMode.ColorManageToSRgb);
        using var jpeg = new InMemoryRandomAccessStream();
        var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.JpegEncoderId, jpeg);
        encoder.SetPixelData(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore, size, size, 96, 96, pixels.DetachPixelData());
        await encoder.FlushAsync();
        using var reader = new DataReader(jpeg.GetInputStreamAt(0));
        var bytes = new byte[checked((int)jpeg.Size)];
        await reader.LoadAsync((uint)bytes.Length);
        reader.ReadBytes(bytes);
        return Convert.ToBase64String(bytes);
    }
}
