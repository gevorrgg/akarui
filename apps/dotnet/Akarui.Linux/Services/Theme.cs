using System.Globalization;
using System.Text;
using Akarui.Shared;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Services;

/// <summary>A colour for Cairo, with each part between 0 and 1.</summary>
public readonly record struct Rgba(double Red, double Green, double Blue, double Alpha = 1)
{
    public static Rgba Parse(string hex)
    {
        var digits = hex.TrimStart('#');
        var red = ReadPart(digits, 0);
        var green = ReadPart(digits, 2);
        var blue = ReadPart(digits, 4);
        var hasAlpha = digits.Length == 8;
        var alpha = hasAlpha ? ReadPart(digits, 6) : 1;

        return new Rgba(red, green, blue, alpha);
    }

    public Rgba WithAlpha(double alpha) => this with { Alpha = alpha };

    public void Use(Cairo.Context context) => context.SetSourceRgba(Red, Green, Blue, Alpha);

    private static double ReadPart(string digits, int start)
    {
        var part = int.Parse(digits.AsSpan(start, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);

        return part / 255.0;
    }
}

/// <summary>
/// The appearance of the Linux app: the shared design tokens turned into libadwaita colours and a
/// small style sheet. Content stays flat in the palette's own page colour.
/// </summary>
public sealed class Theme(ThemeColors colors)
{
    public const double ModelBox = 109;
    public const double InkWidth = 4.2;
    public const double ModelStrokeWidth = 3.6;
    public const double GhostOpacity = 0.28;
    public const double StrokeMillisecondsPerUnit = 6;

    public ThemeColors Colors { get; } = colors;
    public bool IsDark => Colors.IsDark;
    public double Gap => Colors.Gap;
    public double CharacterSize => Colors.CharacterSize;
    public double CanvasSize => Colors.CanvasSize;
    public bool UsesAnimations => Colors.UsesAnimations;

    public string CharacterFamily => Colors.UsesGothicCharacters ? FontSetup.GothicFamily : FontSetup.TextbookFamily;

    public Rgba Ink => Rgba.Parse(Colors.Ink);
    public Rgba Muted => Rgba.Parse(Colors.Muted);
    public Rgba Ghost => Rgba.Parse(Colors.Ghost);
    public Rgba Accent => Rgba.Parse(Colors.Accent);
    public Rgba Surface => Rgba.Parse(Colors.Surface);
    public Rgba Good => Rgba.Parse(Colors.Good);
    public Rgba Missed => Rgba.Parse(Colors.Missed);

    public static Theme Create(Settings settings, bool deviceIsDark)
    {
        var colors = ThemeTokens.Create(settings.Appearance, settings.Drawing, deviceIsDark);

        return new Theme(colors);
    }

    /// <summary>Libadwaita's named colours and Akarui's own classes, for the whole display.</summary>
    public string CreateStyleSheet()
    {
        var c = Colors;
        var css = new StringBuilder();

        css.AppendLine($"@define-color accent_bg_color {c.Accent};");
        css.AppendLine($"@define-color accent_fg_color {c.OnAccent};");
        css.AppendLine($"@define-color accent_color {c.Accent};");
        css.AppendLine($"@define-color window_bg_color {c.Page};");
        css.AppendLine($"@define-color window_fg_color {c.Ink};");
        css.AppendLine($"@define-color view_bg_color {c.Page};");
        css.AppendLine($"@define-color view_fg_color {c.Ink};");
        css.AppendLine($"@define-color headerbar_bg_color {c.Page};");
        css.AppendLine($"@define-color headerbar_fg_color {c.Ink};");
        css.AppendLine($"@define-color card_bg_color {c.Surface};");
        css.AppendLine($"@define-color card_fg_color {c.Ink};");
        css.AppendLine($"@define-color dialog_bg_color {c.Page};");
        css.AppendLine($"@define-color popover_bg_color {c.Surface};");
        css.AppendLine($"@define-color success_color {c.Good};");
        css.AppendLine($"@define-color error_color {c.Missed};");
        css.AppendLine($"@define-color warning_color {c.Fair};");

        css.AppendLine($$"""
            headerbar { box-shadow: none; }
            .muted { color: {{c.Muted}}; }
            .accent-text { color: {{c.Accent}}; }
            .caption-text { font-size: 13px; }
            .body-large { font-size: 17px; }
            .title-text { font-size: 22px; font-weight: 600; }
            .headline-text { font-size: 28px; font-weight: 600; }
            .japanese { font-family: "{{CharacterFamily}}", "{{FontSetup.GothicFamily}}"; }
            .gothic { font-family: {{FontSetup.GothicFamily}}; }
            .start-button { border-radius: 28px; padding: 16px 40px; min-width: 260px; font-size: 17px; font-weight: 600; }
            .option { border-radius: 19px; padding: 14px 18px; background: {{c.Surface}}; border: 1px solid {{c.Ghost}}; font-size: 16px; }
            .option.chosen { border-color: {{c.Accent}}; background: {{c.AccentSoft}}; }
            .option.right { border-color: {{c.Good}}; background: {{c.GoodSoft}}; color: {{c.Ink}}; }
            .option.wrong { border-color: {{c.Missed}}; background: {{c.MissedSoft}}; color: {{c.Ink}}; }
            .option.dimmed { opacity: 0.55; }
            .option:disabled { color: {{c.Ink}}; }
            .segmented { background: {{c.AccentSoft}}; border-radius: 12px; padding: 3px; }
            .segmented > button { border-radius: 10px; background: transparent; box-shadow: none; padding: 6px 14px; }
            .segmented > button:checked { background: {{c.Surface}}; color: {{c.Ink}}; }
            .feedback { border-radius: 28px; padding: 20px 22px; }
            .feedback.good { background: {{c.GoodSoft}}; }
            .feedback.fair { background: {{c.FairSoft}}; }
            .feedback.missed { background: {{c.MissedSoft}}; }
            .tone-good { color: {{c.Good}}; }
            .tone-fair { color: {{c.Fair}}; }
            .tone-missed { color: {{c.Missed}}; }
            .surface { background: {{c.Surface}}; border-radius: 19px; border: 1px solid {{c.Ghost}}; }
            .tile { border-radius: 12px; padding: 6px; min-width: 64px; min-height: 72px; }
            gridview > child, gridview > child:hover, gridview > child:selected { background: none; padding: 0; }
            .card-tile { border-radius: 16px; transition: background-color 120ms ease-out; }
            .card-tile:hover { background: mix({{c.Surface}}, {{c.Ink}}, 0.07); }
            .card-tile:active { background: mix({{c.Surface}}, {{c.Ink}}, 0.12); }
            .speaker { color: {{c.Accent}}; min-width: 36px; min-height: 36px; }
            .divider { background: {{c.Ghost}}; min-height: 1px; }
            .progress-track trough { min-height: 3px; background: {{c.Ghost}}; }
            .progress-track progress { min-height: 3px; background: {{c.Accent}}; }
            .rating:checked { background: {{c.Accent}}; color: {{c.OnAccent}}; }
            .swatch { min-width: 30px; min-height: 30px; border-radius: 15px; padding: 0; }
            .swatch:checked { box-shadow: 0 0 0 3px {{c.Page}}, 0 0 0 5px {{c.Ink}}; }
            .blank { border-bottom: 2px solid {{c.Accent}}; min-width: 40px; }
            scrollbar { opacity: 0; }
            """);

        return css.ToString();
    }

    public Rgba ToneColor(string tone) => Rgba.Parse(Colors.ToneColor(tone));

    public Rgba ActivityShade(int shade)
    {
        var shades = Colors.ActivityShades;
        var index = Math.Clamp(shade, 0, shades.Count - 1);

        return Rgba.Parse(shades[index]);
    }
}
