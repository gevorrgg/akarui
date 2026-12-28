namespace Akarui.Linux.Controls;

/// <summary>Adwaita's floating desktop dialogs ignore the shade. Consume a click there before it
/// reaches the page beneath. Only attach this to informational dialogs, never an editor or session.</summary>
internal static class DialogDismissal
{
    public static void CloseOnOutsideClick(this Adw.Dialog dialog, Gtk.Window window)
    {
        var click = Gtk.GestureClick.New();
        click.SetPropagationPhase(Gtk.PropagationPhase.Capture);
        click.OnPressed += (_, args) =>
        {
            if (window is not Adw.ApplicationWindow host || host.GetVisibleDialog() != dialog ||
                dialog.GetChild() is not { } content ||
                !window.TranslateCoordinates(content, args.X, args.Y, out var left, out var top))
            {
                return;
            }

            if (left < 0 || top < 0 || left >= content.GetWidth() || top >= content.GetHeight())
            {
                click.SetState(Gtk.EventSequenceState.Claimed);
                dialog.Close();
            }
        };
        window.AddController(click);
        dialog.OnClosed += (_, _) => window.RemoveController(click);
    }
}
