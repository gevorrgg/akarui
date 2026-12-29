namespace Akarui.Shared;

/// <summary>Stable route keys shared by the desktop sidebars, shortcuts and slide direction.
/// Subpages have their own route for returning from practice but share Profile's selection.</summary>
public static class DesktopPages
{
    public static IReadOnlyList<(string Name, string Title)> Ordered { get; } =
    [
        ("learn", "Learn"),
        ("decks", "Lessons"),
        ("reading", "Reading"),
        ("cards", "Cards"),
        ("profile", "Profile"),
    ];

    public static string SidebarSelection(string route) => route switch
    {
        "settings" or "exercises" or "progress" => "profile",
        _ => route,
    };

    /// <summary>The former Progress desktop shortcut is still valid, but not a sixth page.</summary>
    public static string Destination(string route) => route == "progress" ? "profile" : route;
}
