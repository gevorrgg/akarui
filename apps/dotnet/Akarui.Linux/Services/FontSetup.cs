using System.Runtime.InteropServices;

namespace Akarui.Linux.Services;

/// <summary>
/// Makes the bundled Klee One font known to fontconfig for this process only, so the textbook
/// handwriting style works without installing anything.
/// </summary>
public static partial class FontSetup
{
    public const string TextbookFamily = "Klee One SemiBold";
    public const string GothicFamily = "Noto Sans CJK JP, Noto Sans JP, IPAexGothic, sans-serif";

    public static void RegisterBundledFonts()
    {
        var fontPath = Path.Combine(AppContext.BaseDirectory, "Fonts", "klee-one.ttf");

        if (!File.Exists(fontPath))
        {
            return;
        }

        try
        {
            AddApplicationFont(IntPtr.Zero, fontPath);
        }
        catch (DllNotFoundException)
        {
            // Without fontconfig the gothic font is used instead.
        }
    }

    [LibraryImport("libfontconfig.so.1", EntryPoint = "FcConfigAppFontAddFile", StringMarshalling = StringMarshalling.Utf8)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AddApplicationFont(IntPtr config, string filePath);
}
