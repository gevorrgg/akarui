namespace Akarui.Shared;

/// <summary>Stable route keys shared by the desktop sidebars, shortcuts and slide direction.
/// The position of a page never becomes its identity. Icons remain native to each toolkit.</summary>
public static class DesktopPages
{
    public static IReadOnlyList<(string Name, string Title)> Ordered { get; } =
    [
        ("learn", "Learn"),
        ("decks", "Lessons"),
        ("cards", "Cards"),
        ("exercises", "Exercises"),
        ("reading", "Reading"),
        ("progress", "Progress"),
        ("settings", "Settings"),
    ];
}
