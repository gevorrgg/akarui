using Akarui.Windows.Controls;
using Akarui.Windows.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Akarui.Windows.Views;

/// <summary>
/// The small coloured squares before a row of Exercises, as in the Mac's System Settings: one per
/// session type and per kind of exercise.
/// </summary>
public static class ExerciseIcons
{
    private const string Blue = "#1F74F0";
    private const string Sky = "#2D9CDB";
    private const string Teal = "#1FA8B0";
    private const string Pink = "#EC3C6C";
    private const string Purple = "#9A4FD8";
    private const string Red = "#E9372A";
    private const string Indigo = "#5856D6";
    private const string Green = "#2FB452";
    private const string Brown = "#9C7A56";
    private const string Gray = "#82828A";

    // Segoe Fluent Icons glyphs with no name in Glyphs.
    private const string SparklesGlyph = "\uE734";
    private const string HearingGlyph = "\uE7F6";
    private const string ShuffleGlyph = "\uE8B1";
    private const string TargetGlyph = "\uE81D";
    private const string EyeGlyph = "\uE890";
    private const string ChatGlyph = "\uE8BD";
    private const string GridGlyph = "\uE8A9";
    private const string MindGlyph = "\uEA80";

    /// <summary>A built-in session type's own symbol; a session type of the learner's own gets the options symbol.</summary>
    public static Border SessionType(string sessionTypeId) => sessionTypeId switch
    {
        "smart" => SymbolTile(SparklesGlyph, Blue),
        "writer" => SymbolTile(Glyphs.Pencil, Sky),
        "reader" => SymbolTile(Glyphs.Reading, Teal),
        "listener" => SymbolTile(HearingGlyph, Pink),
        "five-way" => SymbolTile(ShuffleGlyph, Purple),
        "rescue" => SymbolTile(TargetGlyph, Red),
        _ => SymbolTile(Glyphs.Options, Gray),
    };

    /// <summary>The symbol of the cards marked "Repeat more often".</summary>
    public static Border DifficultCards() => SymbolTile(Glyphs.Sync, Blue);

    /// <summary>The symbol of a kind of exercise.</summary>
    public static Border Category(string category) => category switch
    {
        "recognition" => SymbolTile(EyeGlyph, Indigo),
        "reading" => SymbolTile(Glyphs.Reading, Teal),
        "writing" => SymbolTile(Glyphs.Pencil, Sky),
        "listening" => SymbolTile(HearingGlyph, Pink),
        "vocabulary" => SymbolTile(ChatGlyph, Green),
        "structure" => SymbolTile(GridGlyph, Brown),
        "recall" => SymbolTile(MindGlyph, Purple),
        _ => SymbolTile(Glyphs.Options, Gray),
    };

    private static Border SymbolTile(string glyph, string color)
    {
        var icon = Ui.Icon(glyph, 13);
        icon.Foreground = new SolidColorBrush(Microsoft.UI.Colors.White);
        icon.HorizontalAlignment = HorizontalAlignment.Center;
        icon.VerticalAlignment = VerticalAlignment.Center;

        return Tile(icon, color);
    }

    private static Border Tile(UIElement content, string color) => new()
    {
        Child = content,
        Width = 24,
        Height = 24,
        CornerRadius = new CornerRadius(6),
        Background = new SolidColorBrush(Theme.ParseColor(color)),
    };
}
