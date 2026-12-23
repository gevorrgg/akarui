using System.Text.Json;
using Akarui.Shared.Protocol;

namespace Akarui.Shared;

/// <summary>
/// The colours and sizes of one appearance, read from spec/design-tokens.json. Colours are
/// "#rrggbb" or "#rrggbbaa" text, so each platform can turn them into its own colour type.
/// </summary>
public sealed record ThemeColors(
    bool IsDark,
    string Page,
    string Surface,
    string Ink,
    string Muted,
    string Ghost,
    string Accent,
    string AccentSoft,
    string OnAccent,
    string Good,
    string GoodSoft,
    string Fair,
    string FairSoft,
    string Missed,
    string MissedSoft,
    IReadOnlyList<string> ActivityShades,
    double CharacterSize,
    double CanvasSize,
    bool IsCompact,
    bool UsesGothicCharacters,
    bool UsesAnimations)
{
    public double Gap => IsCompact ? 10 : 16;

    public string ToneColor(string tone)
    {
        return tone switch
        {
            "good" => Good,
            "fair" => Fair,
            _ => Missed,
        };
    }

    public string ToneSoftColor(string tone)
    {
        return tone switch
        {
            "good" => GoodSoft,
            "fair" => FairSoft,
            _ => MissedSoft,
        };
    }
}

public static class ThemeTokens
{
    private static JsonDocument? tokens;

    /// <summary>Where the tokens file is copied next to the app.</summary>
    public static string FilePath => Path.Combine(AppContext.BaseDirectory, "Tokens", "design-tokens.json");

    public static ThemeColors Create(AppearanceSettings appearance, DrawingSettings drawing, bool deviceIsDark)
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
        var activityShades = activity.EnumerateArray().Select(shade => shade.GetString()!).ToList();
        var (missed, missedSoft) = ChooseMistakeColors(appearance.Palette, semantic, isDark);

        return new ThemeColors(
            IsDark: isDark,
            Page: Read(palette, "page"),
            Surface: Read(palette, "surface"),
            Ink: Read(palette, "ink"),
            Muted: Read(palette, "muted"),
            Ghost: Read(palette, "ghost"),
            Accent: Read(palette, "accent"),
            AccentSoft: Read(palette, "accentSoft"),
            OnAccent: Read(palette, "onAccent"),
            Good: Read(semantic, "good"),
            GoodSoft: Read(semantic, "goodSoft"),
            Fair: Read(semantic, "fair"),
            FairSoft: Read(semantic, "fairSoft"),
            Missed: missed,
            MissedSoft: missedSoft,
            ActivityShades: activityShades,
            CharacterSize: characterSizes.GetProperty(appearance.CharacterSize).GetDouble(),
            CanvasSize: canvasSizes.GetProperty(drawing.CanvasSize).GetDouble(),
            IsCompact: appearance.Layout == "compact",
            UsesGothicCharacters: appearance.CharacterFont == "gothic",
            UsesAnimations: appearance.UsesAnimations);
    }

    /// <summary>The accent of a palette, for the swatches in the settings.</summary>
    public static string AccentOf(string paletteName, bool isDark)
    {
        var mode = isDark ? "dark" : "light";
        var palette = FindPalette(LoadTokens().RootElement, paletteName).GetProperty(mode);

        return Read(palette, "accent");
    }

    /// <summary>With the red palette, mistakes are purple so that they do not look like selections.</summary>
    private static (string Missed, string MissedSoft) ChooseMistakeColors(string paletteName, JsonElement semantic, bool isDark)
    {
        var usesPurpleForMistakes = paletteName == "red";

        if (!usesPurpleForMistakes)
        {
            return (Read(semantic, "missed"), Read(semantic, "missedSoft"));
        }

        if (isDark)
        {
            return ("#dba6f2", "#402350");
        }

        return ("#7d2a96", "#f4e4fa");
    }

    private static JsonElement FindPalette(JsonElement root, string paletteName)
    {
        var palettes = root.GetProperty("palettes");

        if (palettes.TryGetProperty(paletteName, out var palette))
        {
            return palette;
        }

        return palettes.GetProperty("blue");
    }

    private static string Read(JsonElement group, string name) => group.GetProperty(name).GetString()!;

    private static JsonDocument LoadTokens()
    {
        tokens ??= JsonDocument.Parse(File.ReadAllText(FilePath));

        return tokens;
    }
}
