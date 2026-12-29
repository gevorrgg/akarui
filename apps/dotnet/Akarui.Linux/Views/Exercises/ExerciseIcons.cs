using Akarui.Shared;

namespace Akarui.Linux.Views;

/// <summary>The same symbolic artwork throughout Exercises. A Quick Practice tile already
/// provides its own background, so show only the foreground glyph there.</summary>
internal static class ExerciseIcons
{
    public static Gtk.Widget SessionType(string id) => Round(ExerciseSymbols.Session(id));
    public static Gtk.Widget Category(string id) => Round(ExerciseSymbols.For(id));
    public static Gtk.Widget DifficultCards() => Round(ExerciseSymbol.Difficult);
    public static Gtk.Widget Library() => Round(ExerciseSymbol.Library);
    public static Gtk.Widget Shortcut(string id) => Image(ExerciseSymbols.For(id));

    private static Gtk.Widget Round(ExerciseSymbol symbol)
    {
        var circle = Gtk.CenterBox.New();
        circle.SetCenterWidget(Image(symbol));
        circle.SetHalign(Gtk.Align.Center);
        circle.SetValign(Gtk.Align.Center);
        circle.AddCssClass("exercise-icon");
        return circle;
    }

    private static Gtk.Widget Image(ExerciseSymbol symbol)
    {
        var icon = symbol switch
        {
            ExerciseSymbol.Smart => "sparkles",
            ExerciseSymbol.Handwriting => "handwriting",
            ExerciseSymbol.Reading => "reading",
            ExerciseSymbol.Listening => "headphones",
            ExerciseSymbol.Mix => "shuffle",
            ExerciseSymbol.Target => "target",
            ExerciseSymbol.Difficult => "flag",
            ExerciseSymbol.Saved => "bookmark",
            ExerciseSymbol.Recognition => "eye",
            ExerciseSymbol.Writing => "write",
            ExerciseSymbol.Vocabulary => "dictionary",
            ExerciseSymbol.Structure => "grid",
            ExerciseSymbol.Recall => "mind",
            ExerciseSymbol.Matching => "match",
            ExerciseSymbol.Custom => "tune",
            _ => "exercises",
        };
        var image = Gtk.Image.NewFromIconName($"akarui-{icon}-symbolic");
        image.SetPixelSize(18);
        image.AddCssClass("accent-text");
        return image;
    }
}
