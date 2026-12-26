namespace Akarui.Linux.Views;

/// <summary>
/// The small coloured squares before a row of Exercises, as in the Mac's System Settings: one per
/// session type and per kind of exercise. The colours are CSS classes of the app's style.
/// </summary>
public static class ExerciseIcons
{
    /// <summary>A built-in session type's own symbol; a session type of the learner's own gets the sliders.</summary>
    public static Gtk.Widget SessionType(string sessionTypeId) => sessionTypeId switch
    {
        "smart" => SymbolTile("sparkles", "blue"),
        "writer" => SymbolTile("write", "sky"),
        "reader" => SymbolTile("book", "teal"),
        "listener" => SymbolTile("hearing", "pink"),
        "five-way" => SymbolTile("shuffle", "purple"),
        "rescue" => SymbolTile("target", "red"),
        _ => SymbolTile("tune", "gray"),
    };

    /// <summary>The symbol of the cards marked "Repeat more often".</summary>
    public static Gtk.Widget DifficultCards() => SymbolTile("shuffle", "blue");

    /// <summary>The symbol of a kind of exercise.</summary>
    public static Gtk.Widget Category(string category) => category switch
    {
        "recognition" => SymbolTile("eye", "indigo"),
        "reading" => SymbolTile("book", "teal"),
        "writing" => SymbolTile("write", "sky"),
        "listening" => SymbolTile("hearing", "pink"),
        "vocabulary" => SymbolTile("chat", "green"),
        "structure" => SymbolTile("grid", "brown"),
        "recall" => SymbolTile("mind", "purple"),
        _ => SymbolTile("tune", "gray"),
    };

    private static Gtk.Widget SymbolTile(string symbolName, string colorClass)
    {
        var image = Gtk.Image.NewFromIconName($"akarui-{symbolName}-symbolic");
        image.SetPixelSize(14);

        return Tile(image, colorClass);
    }

    private static Gtk.Widget Tile(Gtk.Widget content, string colorClass)
    {
        var tile = Gtk.CenterBox.New();
        tile.SetCenterWidget(content);
        tile.AddCssClass("exercise-icon");
        tile.AddCssClass(colorClass);
        tile.SetValign(Gtk.Align.Center);

        return tile;
    }
}
