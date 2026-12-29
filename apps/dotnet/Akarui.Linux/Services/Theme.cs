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
    public Rgba AccentSoft => Rgba.Parse(Colors.AccentSoft);
    public Rgba Accent => Rgba.Parse(Colors.Accent);
    public Rgba Surface => Rgba.Parse(Colors.Surface);
    public Rgba Good => Rgba.Parse(Colors.Good);
    public Rgba Missed => Rgba.Parse(Colors.Missed);

    public static Theme Create(Settings settings, bool deviceIsDark)
    {
        var colors = ThemeTokens.Create(settings.Appearance, settings.Drawing, deviceIsDark);

        // As on the Mac, the window keeps the desktop's own backgrounds (libadwaita's window and card
        // colours); the palette shows in the accent and the other colours.
        var desktopColors = colors with
        {
            Page = colors.IsDark ? "#222226" : "#fafafb",
            Surface = colors.IsDark ? "#2e2e32" : "#ffffff",
        };

        return new Theme(desktopColors);
    }

    /// <summary>Libadwaita's named colours and Akarui's own classes, for the whole display.</summary>
    public string CreateStyleSheet()
    {
        var c = Colors;
        var css = new StringBuilder();

        css.AppendLine($"@define-color accent_bg_color {c.AccentFill};");
        css.AppendLine($"@define-color accent_fg_color {c.OnAccent};");
        css.AppendLine($"@define-color accent_color {c.Accent};");
        css.AppendLine($"@define-color success_color {c.Good};");
        css.AppendLine($"@define-color error_color {c.Missed};");
        css.AppendLine($"@define-color warning_color {c.Fair};");

        css.AppendLine($$"""
            headerbar { box-shadow: none; }
            .muted { color: {{c.Muted}}; }
            .mark-difficult:checked { color: {{(c.IsDark ? "#ffac55" : "#af4a00")}}; }
            .mark-saved:checked { color: {{(c.IsDark ? "#80baff" : "#165fca")}}; }
            .accent-text { color: {{c.Accent}}; }
            .caption-text { font-size: 13px; }
            .ghost-text { color: {{c.Ghost}}; }
            .small-stars { font-size: 11px; }
            .body-large { font-size: 17px; }
            .title-text { font-size: 22px; font-weight: 600; }
            .headline-text { font-size: 28px; font-weight: 600; }
            .japanese { font-family: "{{CharacterFamily}}", "{{FontSetup.GothicFamily}}"; }
            .gothic { font-family: {{FontSetup.GothicFamily}}; }
            button.start-button { border-radius: 28px; min-height: 30px; padding: 12px 26px; font-size: 17px; font-weight: 600; }
            button.practice-pin { border-radius: 19px; }
            button.practice-pin:focus-visible, button.practice-pin.choosing {
                outline: none; box-shadow: inset 0 0 0 2px {{c.Accent}};
            }
            .segmented.compact > button { padding: 6px 7px; min-width: 22px; }
            .option { border-radius: 19px; padding: 14px 18px; background: {{c.Surface}}; border: 1px solid {{c.Ghost}}; font-size: 16px; }
            .option.chosen { border-color: {{c.Accent}}; background: {{c.AccentSoft}}; }
            .option.right { border-color: {{c.Good}}; background: {{c.GoodSoft}}; color: {{c.Ink}}; }
            .option.wrong { border-color: {{c.Missed}}; background: {{c.MissedSoft}}; color: {{c.Ink}}; }
            .option.dimmed { opacity: 0.55; }
            .option:disabled { color: {{c.Ink}}; }
            .segmented { background: {{c.AccentSoft}}; border-radius: 12px; padding: 3px; }
            .segmented > button { border-radius: 10px; background: transparent; box-shadow: none; padding: 6px 14px; }
            .segmented > button:checked { background: {{c.Surface}}; color: {{c.Ink}}; }
            .segmented > button.saved-filter:checked { color: {{c.Accent}}; }
            .feedback { border-radius: 28px; padding: 20px 22px; background: {{c.Surface}}; }
            .right-answer { background: {{c.GoodSoft}}; box-shadow: inset 0 0 0 1px {{c.Good}}; }
            .tone-good { color: {{c.Good}}; }
            .surface { background: {{c.Surface}}; border-radius: 19px; border: 1px solid {{c.Ghost}}; }
            .tile { border-radius: 12px; padding: 6px; min-width: 64px; min-height: 72px; }
            gridview > child, gridview > child:hover, gridview > child:selected { background: none; padding: 0; }
            listview.lesson-library, listview.lesson-library > row { background: none; padding: 0; }
            listview.lesson-library > row:hover, button.lesson-section, button.lesson-section:hover,
            button.lesson-section:active { background: none; box-shadow: none; }
            button.lesson-section { padding: 0; margin: 0; min-height: 28px; }
            .lesson-topic { font-weight: 600; }
            .lesson-arrow.animated { transition: transform 140ms ease-out; }
            .lesson-arrow.expanded { transform: rotate(90deg); }
            .lesson-row { background: {{c.Surface}}; border-bottom: 1px solid {{c.Ghost}}; }
            .lesson-row.first { border-top-left-radius: 12px; border-top-right-radius: 12px; }
            .lesson-row.last { border-bottom-left-radius: 12px; border-bottom-right-radius: 12px; border-bottom: 0; }
            .lesson-row > row.activatable:hover { background: alpha({{c.Ink}}, 0.06); }
            .card-tile { border-radius: 16px; padding: 0; transition: background-color 120ms ease-out; }
            .card-tile:hover { background: mix({{c.Surface}}, {{c.Ink}}, 0.07); }
            .card-tile:active { background: mix({{c.Surface}}, {{c.Ink}}, 0.12); }
            .speaker { color: {{c.Accent}}; min-width: 36px; min-height: 36px; }
            .divider { background: {{c.Ghost}}; min-height: 1px; }
            .progress-track trough { min-height: 3px; background: {{c.Ghost}}; }
            .progress-track progress { min-height: 3px; background: {{c.Accent}}; }
            .lesson-stage trough, .lesson-stage progress {
                min-height: 2px; border: none; border-radius: 1px; padding: 0;
            }
            menubutton.course-indicator > button { padding: 0 3px; }
            progressbar.lesson-progress, progressbar.lesson-progress trough { min-width: 62px; }
            .rating:checked { background: {{c.AccentFill}}; color: {{c.OnAccent}}; }
            .swatch { min-width: 30px; min-height: 30px; border-radius: 15px; padding: 0; }
            .swatch:checked { box-shadow: 0 0 0 3px {{c.Page}}, 0 0 0 5px {{c.Ink}}; }
            .blank { border-bottom: 2px solid {{c.Accent}}; min-width: 40px; }
            .tonal { background: {{c.AccentSoft}}; color: {{c.Accent}}; }
            .tonal:hover { background: mix({{c.AccentSoft}}, {{c.Accent}}, 0.12); }
            .kanji-item { border-radius: 12px; padding: 8px 4px; border: 1.5px solid transparent; }
            .kanji-item.learned, .peek-tile.learned, .legend-swatch.learned { border-color: {{c.Good}}; }
            .kanji-item.learning, .peek-tile.learning, .legend-swatch.learning { border-color: alpha({{c.Accent}}, 0.45); }
            .peek-tile { border-radius: 10px; background: alpha(@window_bg_color, 0.6); border: 1.5px solid transparent; }
            .legend-swatch { min-width: 14px; min-height: 14px; border-radius: 4px; border: 2px solid transparent; }
            .level-badge { border-radius: 999px; padding: 2px 10px; background: {{c.AccentSoft}}; color: {{c.Accent}}; font-size: 12px; font-weight: 600; }
            .reading-row { padding: 14px 16px; }
            .reading-source { padding-left: 0; padding-right: 0; }
            .chosen-row { background: alpha({{c.Accent}}, 0.12); }
            .navigation-sidebar > row:selected { background: {{c.AccentSoft}}; color: {{c.Accent}}; }
            .navigation-sidebar > row:selected:hover { background: mix({{c.AccentSoft}}, {{c.Accent}}, 0.08); }
            .navigation-sidebar > row:selected label { font-weight: 600; }
            .peek-dim { background: rgba(0, 0, 0, 0.12); opacity: 0; transition: opacity 180ms ease-out; }
            .peek-dim.open { opacity: 1; }
            .peek-card { background: {{c.Surface}}; border-radius: 24px; border: 1px solid {{c.Ghost}}; box-shadow: 0 10px 24px rgba(0, 0, 0, 0.18); }
            .peek-host { opacity: 0; transform: scale(0.90); transition: opacity 160ms ease-out, transform 160ms ease-in; }
            .peek-host.open { opacity: 1; transform: none; transition: opacity 160ms ease-out, transform 200ms ease-out; }
            .exercise-icon { min-width: 36px; min-height: 36px; border-radius: 999px; background: alpha({{c.Accent}}, 0.09); }
            .exercise-icon image { color: {{c.Accent}}; -gtk-icon-style: symbolic; }
            .exercise-section list.boxed-list, list.exercise-list {
                background: transparent; border: none; box-shadow: none; border-radius: 0;
            }
            .exercise-section list.boxed-list > row, list.exercise-list > row {
                background: transparent; border: none; box-shadow: none; border-radius: 8px; min-height: 56px;
            }
            .exercise-section list.boxed-list > row + row { border-top: 1px solid alpha({{c.Ink}}, 0.08); }
            .exercise-section list.boxed-list > row.activatable:hover, list.exercise-list > row:hover { background: alpha({{c.Ink}}, 0.05); }
            .exercise-section list.boxed-list > row.activatable:active, list.exercise-list > row:active { background: alpha({{c.Ink}}, 0.09); }
            .launch-badge { font-size: 12px; padding: 1px 8px; border-radius: 999px; background: alpha(currentColor, 0.09); color: {{c.Muted}}; }
            .launch-play { color: alpha(currentColor, 0.35); }
            .preference { min-width: 28px; min-height: 28px; padding: 0; color: alpha(currentColor, 0.4); }
            .preference.liked { color: #ec3c6c; }
            .preference.disliked { color: {{c.Ink}}; }
            .quick-reading { padding: 20px; border-radius: 16px; }
            .chip { border-radius: 999px; padding: 4px 14px; min-height: 0; background: transparent; box-shadow: inset 0 0 0 1px alpha(currentColor, 0.18); font-weight: normal; }
            .chip:hover { background: alpha(currentColor, 0.06); }
            .chip:checked { background: {{c.AccentSoft}}; color: {{c.Accent}}; box-shadow: none; font-weight: 600; }
            .reader-piece { border-radius: 4px; padding: 0; min-height: 0; min-width: 0; background: none; box-shadow: none; }
            .reader-piece:hover { background: alpha({{c.Accent}}, 0.10); }
            .reader-piece.chosen { background: alpha({{c.Accent}}, 0.18); }
            .ruby { color: {{c.Muted}}; }
            .ruby.from-source { color: {{c.Accent}}; }
            .coverage-value { font-size: 20px; font-weight: 600; }
            scrollbar { opacity: 0; }
            """);

        if (!UsesAnimations)
        {
            css.AppendLine(".peek-host, .peek-host.open, .peek-dim { transition: none; transform: none; }");
        }
        return css.ToString();
    }

    public Rgba ActivityShade(int shade)
    {
        var shades = Colors.ActivityShades;
        var index = Math.Clamp(shade, 0, shades.Count - 1);

        return Rgba.Parse(shades[index]);
    }
}
