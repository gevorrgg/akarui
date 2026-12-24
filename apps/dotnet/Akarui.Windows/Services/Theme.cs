using System.Text.Json;
using Akarui.Shared.Protocol;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace Akarui.Windows.Services;

/// <summary>
/// The colours, sizes and fonts of Akarui, read from spec/design-tokens.json so that every platform
/// draws from the same values. A new Theme is made whenever the appearance settings change.
/// </summary>
public sealed class Theme
{
    private static JsonDocument? tokens;

    public required bool IsDark { get; init; }
    public required Color Page { get; init; }
    public required Color Surface { get; init; }
    public required Color Ink { get; init; }
    public required Color Muted { get; init; }
    public required Color Ghost { get; init; }
    public required Color Accent { get; init; }
    public required Color AccentSoft { get; init; }
    public required Color OnAccent { get; init; }
    public required Color Good { get; init; }
    public required Color GoodSoft { get; init; }
    public required Color Fair { get; init; }
    public required Color FairSoft { get; init; }
    public required Color Missed { get; init; }
    public required Color MissedSoft { get; init; }
    public required IReadOnlyList<Color> ActivityShades { get; init; }

    public required FontFamily CharacterFont { get; init; }
    public required double CharacterSize { get; init; }
    public required double CanvasSize { get; init; }
    public required bool IsCompact { get; init; }
    public required bool UsesAnimations { get; init; }

    /// <summary>The title bar and the navigation pane: the page's colour, a shade towards the ink.</summary>
    public Color Frame => Mix(Page, Ink, 0.05);

    public double Gap => IsCompact ? 10 : 16;
    public double RowHeight => IsCompact ? 42 : 52;

    public const double ControlRadius = 12;
    public const double OptionRadius = 19;
    public const double CardRadius = 28;
    public const double ModelBox = 109;
    public const double InkWidth = 4.2;
    public const double ModelStrokeWidth = 3.6;
    public const double GhostOpacity = 0.28;
    public const double StrokeMillisecondsPerUnit = 6;

    public static readonly FontFamily InterfaceFont = new("Segoe UI Variable Text, Segoe UI");
    public static readonly FontFamily GothicFont = new("Yu Gothic UI, Meiryo UI, Segoe UI");
    public static readonly FontFamily TextbookFont = new(FindTextbookFont());

    public static readonly FontFamily SymbolFont = new("Segoe Fluent Icons, Segoe MDL2 Assets");

    /// <summary>Klee One travels with the app, in the Fonts folder next to it.</summary>
    private static string FindTextbookFont()
    {
        return "ms-appx:///Fonts/klee-one.ttf#Klee One SemiBold, Yu Gothic UI";
    }

    public SolidColorBrush Brush(Color color) => new(color);

    public SolidColorBrush PageBrush => new(Page);
    public SolidColorBrush SurfaceBrush => new(Surface);
    public SolidColorBrush InkBrush => new(Ink);
    public SolidColorBrush MutedBrush => new(Muted);
    public SolidColorBrush GhostBrush => new(Ghost);
    public SolidColorBrush AccentBrush => new(Accent);
    public SolidColorBrush AccentSoftBrush => new(AccentSoft);
    public SolidColorBrush OnAccentBrush => new(OnAccent);

    public ElementTheme ElementTheme => IsDark ? ElementTheme.Dark : ElementTheme.Light;

    /// <summary>The colour of a result: good, fair or missed.</summary>
    public Color ToneColor(string tone)
    {
        return tone switch
        {
            "good" => Good,
            "fair" => Fair,
            _ => Missed,
        };
    }

    public Color ToneSoftColor(string tone)
    {
        return tone switch
        {
            "good" => GoodSoft,
            "fair" => FairSoft,
            _ => MissedSoft,
        };
    }

    public static Theme Create(AppearanceSettings appearance, DrawingSettings drawing, bool deviceIsDark)
    {
        var isDark = appearance.ColorMode switch
        {
            "dark" => true,
            "light" => false,
            _ => deviceIsDark,
        };

        var mode = isDark ? "dark" : "light";
        var root = LoadTokens().RootElement;
        var palette = FindPalette(root, appearance.Palette).GetProperty(mode);
        var semantic = root.GetProperty("semantic").GetProperty(mode);
        var activity = root.GetProperty("activity").GetProperty(mode);
        var characterSizes = root.GetProperty("typography").GetProperty("characterSize");
        var canvasSizes = root.GetProperty("drawing").GetProperty("canvasSize");
        var usesPurpleForMistakes = appearance.Palette == "red";

        return new Theme
        {
            IsDark = isDark,
            Page = ReadColor(palette, "page"),
            Surface = ReadColor(palette, "surface"),
            Ink = ReadColor(palette, "ink"),
            Muted = ReadColor(palette, "muted"),
            Ghost = ReadColor(palette, "ghost"),
            Accent = ReadColor(palette, "accent"),
            AccentSoft = ReadColor(palette, "accentSoft"),
            OnAccent = ReadColor(palette, "onAccent"),
            Good = ReadColor(semantic, "good"),
            GoodSoft = ReadColor(semantic, "goodSoft"),
            Fair = ReadColor(semantic, "fair"),
            FairSoft = ReadColor(semantic, "fairSoft"),
            Missed = usesPurpleForMistakes ? PurpleMistakeColor(isDark) : ReadColor(semantic, "missed"),
            MissedSoft = usesPurpleForMistakes ? PurpleMistakeSoftColor(isDark) : ReadColor(semantic, "missedSoft"),
            ActivityShades = activity.EnumerateArray().Select(shade => ParseColor(shade.GetString()!)).ToList(),
            CharacterFont = appearance.CharacterFont == "gothic" ? GothicFont : TextbookFont,
            CharacterSize = characterSizes.GetProperty(appearance.CharacterSize).GetDouble(),
            CanvasSize = canvasSizes.GetProperty(drawing.CanvasSize).GetDouble(),
            IsCompact = appearance.Layout == "compact",
            UsesAnimations = appearance.UsesAnimations,
        };
    }

    /// <summary>The accent of a palette, for the swatches in the settings.</summary>
    public static Color AccentOf(string paletteName, bool isDark)
    {
        var mode = isDark ? "dark" : "light";
        var palette = FindPalette(LoadTokens().RootElement, paletteName).GetProperty(mode);

        return ReadColor(palette, "accent");
    }

    /// <summary>With the red palette, mistakes are purple so that they do not look like selections.</summary>
    private static Color PurpleMistakeColor(bool isDark) => isDark ? ParseColor("#dba6f2") : ParseColor("#7d2a96");

    private static Color PurpleMistakeSoftColor(bool isDark) => isDark ? ParseColor("#402350") : ParseColor("#f4e4fa");

    private static JsonElement FindPalette(JsonElement root, string paletteName)
    {
        var palettes = root.GetProperty("palettes");
        var hasPalette = palettes.TryGetProperty(paletteName, out var palette);

        return hasPalette ? palette : palettes.GetProperty("blue");
    }

    private static JsonDocument LoadTokens()
    {
        if (tokens is null)
        {
            var tokenPath = Path.Combine(AppContext.BaseDirectory, "Assets", "design-tokens.json");
            tokens = JsonDocument.Parse(File.ReadAllText(tokenPath));
        }

        return tokens;
    }

    private static Color ReadColor(JsonElement colors, string name) => ParseColor(colors.GetProperty(name).GetString()!);

    /// <summary>Reads "#rrggbb" or "#rrggbbaa".</summary>
    public static Color ParseColor(string hex)
    {
        var digits = hex.TrimStart('#');
        var red = Convert.ToByte(digits[0..2], 16);
        var green = Convert.ToByte(digits[2..4], 16);
        var blue = Convert.ToByte(digits[4..6], 16);
        var hasAlpha = digits.Length == 8;
        var alpha = hasAlpha ? Convert.ToByte(digits[6..8], 16) : (byte)255;

        return ColorHelper.FromArgb(alpha, red, green, blue);
    }

    /// <summary>
    /// Standard controls (switches, sliders, the accent button, check boxes) take the palette's
    /// accent instead of the Windows accent colour, so the app looks the same everywhere. These are
    /// the WinUI "lightweight styling" keys; they are looked up through the element tree.
    /// </summary>
    public void ApplyToStandardControls(ResourceDictionary resources)
    {
        var hoverAccent = Mix(Accent, IsDark ? Colors.White : Colors.Black, 0.1);
        var pressedAccent = Mix(Accent, IsDark ? Colors.White : Colors.Black, 0.2);
        var accentBrushes = new Dictionary<string, Color>
        {
            ["AccentButtonBackground"] = Accent,
            ["AccentButtonBackgroundPointerOver"] = hoverAccent,
            ["AccentButtonBackgroundPressed"] = pressedAccent,
            ["AccentButtonForeground"] = OnAccent,
            ["AccentButtonForegroundPointerOver"] = OnAccent,
            ["AccentButtonForegroundPressed"] = OnAccent,
            ["AccentButtonBorderBrush"] = Accent,
            ["AccentButtonBorderBrushPointerOver"] = hoverAccent,
            ["AccentButtonBorderBrushPressed"] = pressedAccent,
            ["ToggleButtonBackgroundChecked"] = Accent,
            ["ToggleButtonBackgroundCheckedPointerOver"] = hoverAccent,
            ["ToggleButtonBackgroundCheckedPressed"] = pressedAccent,
            ["ToggleButtonForegroundChecked"] = OnAccent,
            ["ToggleButtonForegroundCheckedPointerOver"] = OnAccent,
            ["ToggleButtonForegroundCheckedPressed"] = OnAccent,
            ["ToggleButtonBorderBrushChecked"] = Accent,
            ["ToggleSwitchFillOn"] = Accent,
            ["ToggleSwitchFillOnPointerOver"] = hoverAccent,
            ["ToggleSwitchFillOnPressed"] = pressedAccent,
            ["ToggleSwitchStrokeOn"] = Accent,
            ["ToggleSwitchKnobFillOn"] = OnAccent,
            ["ToggleSwitchKnobFillOnPointerOver"] = OnAccent,
            ["ToggleSwitchKnobFillOnPressed"] = OnAccent,
            ["SliderThumbBackground"] = Accent,
            ["SliderThumbBackgroundPointerOver"] = hoverAccent,
            ["SliderThumbBackgroundPressed"] = pressedAccent,
            ["SliderTrackValueFill"] = Accent,
            ["SliderTrackValueFillPointerOver"] = hoverAccent,
            ["SliderTrackValueFillPressed"] = pressedAccent,
            ["CheckBoxCheckBackgroundFillChecked"] = Accent,
            ["CheckBoxCheckBackgroundFillCheckedPointerOver"] = hoverAccent,
            ["CheckBoxCheckBackgroundFillCheckedPressed"] = pressedAccent,
            ["CheckBoxCheckBackgroundStrokeChecked"] = Accent,
            ["CheckBoxCheckGlyphForegroundChecked"] = OnAccent,
            ["RadioButtonOuterEllipseCheckedFill"] = Accent,
            ["RadioButtonOuterEllipseCheckedFillPointerOver"] = hoverAccent,
            ["RadioButtonOuterEllipseCheckedStroke"] = Accent,
            ["HyperlinkButtonForeground"] = Accent,
            ["HyperlinkButtonForegroundPointerOver"] = hoverAccent,
            ["HyperlinkButtonForegroundPressed"] = pressedAccent,
            ["NavigationViewSelectionIndicatorForeground"] = Accent,
            ["TextControlBorderBrushFocused"] = Accent,
            ["ProgressBarForeground"] = Accent,
            ["ProgressRingForegroundThemeBrush"] = Accent,
        };

        foreach (var (key, color) in accentBrushes)
        {
            resources[key] = new SolidColorBrush(color);
        }

        resources["ControlCornerRadius"] = new CornerRadius(ControlRadius);
        resources["OverlayCornerRadius"] = new CornerRadius(ControlRadius);
    }

    public static Color Mix(Color first, Color second, double shareOfSecond)
    {
        byte MixChannel(byte a, byte b) => (byte)Math.Round(a + ((b - a) * shareOfSecond));

        return ColorHelper.FromArgb(255, MixChannel(first.R, second.R), MixChannel(first.G, second.G), MixChannel(first.B, second.B));
    }
}
