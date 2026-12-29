using Akarui.Shared;
using Akarui.Windows.Controls;
using Akarui.Windows.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Akarui.Windows.Views;

/// <summary>One native glyph map for Exercises, its settings, and both Quick Practice grids.</summary>
internal static class ExerciseIcons
{
    public static Border SessionType(Theme theme, string id) => Round(theme, ExerciseSymbols.Session(id));
    public static Border Category(Theme theme, string id) => Round(theme, ExerciseSymbols.For(id));
    public static Border DifficultCards(Theme theme) => Round(theme, ExerciseSymbol.Difficult);
    public static Border Library(Theme theme) => Round(theme, ExerciseSymbol.Library);
    public static FontIcon Shortcut(Theme theme, string id) => Icon(theme, ExerciseSymbols.For(id));

    private static Border Round(Theme theme, ExerciseSymbol symbol)
    {
        var tint = theme.Accent;
        tint.A = 24;
        return new Border
        {
            Child = Icon(theme, symbol),
            Width = 36,
            Height = 36,
            CornerRadius = new CornerRadius(18),
            Background = new SolidColorBrush(tint),
        };
    }

    private static FontIcon Icon(Theme theme, ExerciseSymbol symbol)
    {
        var glyph = symbol switch
        {
            ExerciseSymbol.Smart => Glyphs.Star,
            ExerciseSymbol.Handwriting => "\uE929",
            ExerciseSymbol.Reading => Glyphs.Reading,
            ExerciseSymbol.Listening => "\uE7F6",
            ExerciseSymbol.Mix => "\uE8B1",
            ExerciseSymbol.Target => "\uE81D",
            ExerciseSymbol.Difficult => "\uE7C1",
            ExerciseSymbol.Saved => "\uE8A4",
            ExerciseSymbol.Recognition => "\uE890",
            ExerciseSymbol.Writing => Glyphs.Edit,
            ExerciseSymbol.Vocabulary => "\uE82D",
            ExerciseSymbol.Structure => "\uF0E2",
            ExerciseSymbol.Recall => "\uE81C",
            ExerciseSymbol.Matching => "\uE71B",
            ExerciseSymbol.Custom => "\uE9E9",
            _ => Glyphs.Exercises,
        };
        var icon = Ui.Icon(glyph, 18);
        icon.Foreground = theme.AccentBrush;
        icon.HorizontalAlignment = HorizontalAlignment.Center;
        icon.VerticalAlignment = VerticalAlignment.Center;
        return icon;
    }
}
