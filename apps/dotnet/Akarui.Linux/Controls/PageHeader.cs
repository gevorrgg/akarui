namespace Akarui.Linux.Controls;

/// <summary>
/// Leave title and window controls to libadwaita. The entry occupies only the gap between
/// the centred title and the first trailing action; on narrow windows it takes a second line.
/// Both layouts share the same entry, selection and focus, without reparenting it on resize.
/// </summary>
internal sealed class PageHeader
{
    private const int Gap = 12;
    private const int MinimumSearchWidth = 152;
    private const int MaximumSearchWidth = 350;
    private readonly Gtk.Overlay overlay = Gtk.Overlay.New();
    private readonly Gtk.Revealer field = Gtk.Revealer.New();
    private readonly Gtk.ToggleButton toggle = Gtk.ToggleButton.New();
    private readonly Gtk.DrawingArea secondLine = Gtk.DrawingArea.New();
    private readonly Adw.HeaderBar header;
    private readonly Gtk.Widget firstAction;
    private string placeholder;
    private bool fitQueued;

    public Gtk.Widget Widget => overlay;
    public Gtk.SearchEntry Entry { get; } = Gtk.SearchEntry.New();

    public PageHeader(Adw.HeaderBar header, string name, string placeholder, bool animates, Gtk.Widget? otherAction = null)
    {
        this.header = header;
        this.placeholder = placeholder;
        firstAction = otherAction ?? toggle;
        toggle.SetIconName(Ui.Icons.Search);
        toggle.SetTooltipText($"{name} (Ctrl+F)");
        toggle.OnToggled += (_, _) => SetSearchVisible(toggle.GetActive());
        header.PackEnd(toggle);
        if (otherAction is not null)
        {
            header.PackEnd(otherAction);
        }

        Entry.SetPlaceholderText(placeholder);
        Entry.OnStopSearch += (_, _) => toggle.SetActive(false);
        field.SetTransitionType(animates ? Gtk.RevealerTransitionType.Crossfade : Gtk.RevealerTransitionType.None);
        field.SetTransitionDuration(120);
        field.SetChild(Entry);
        field.SetValign(Gtk.Align.Center);
        // A collapsed crossfade revealer can still span the header and receive
        // pointer events before its first fit. Keep the toolbar reachable.
        field.SetCanTarget(false);

        // Overlay children do not contribute to the width of the window, even while closing.
        secondLine.SetHexpand(true);
        secondLine.OnResize += (_, _) => QueueFit();
        overlay.SetChild(Ui.Column(0, Balanced(header), secondLine));
        overlay.AddOverlay(field);
    }

    /// <summary>
    /// Strict centring mirrors the entire group of window controls on the opposite side.
    /// Let the content shrink past that minimum, using the native compact decoration
    /// on small windows. Do not move Close to the opposite side of the user's desktop.
    /// </summary>
    public static Gtk.Widget Balanced(Adw.HeaderBar header)
    {
        var decorations = Gtk.Settings.GetDefault()?.GtkDecorationLayout ?? ":close";
        var closeOnStart = decorations.Split(':')[0].Contains("close", StringComparison.Ordinal);
        var compact = closeOnStart ? "close:" : ":close";
        var narrow = Adw.Breakpoint.New(Adw.BreakpointCondition.Parse("max-width: 540sp"));
        narrow.AddSetter(header, "decoration-layout", new GObject.Value(compact));
        var adaptive = Adw.BreakpointBin.New();
        adaptive.AddBreakpoint(narrow);
        adaptive.SetChild(header);

        // A breakpoint bin deliberately has no minimum size, even on its vertical axis.
        header.Measure(Gtk.Orientation.Vertical, -1, out _, out var height, out _, out _);
        adaptive.SetSizeRequest(1, height);

        return adaptive;
    }

    public void Open()
    {
        toggle.SetActive(true);
        Entry.GrabFocus();
    }

    /// <summary>Close an active search before Escape is handled by the containing page.</summary>
    public bool CloseSearch()
    {
        if (!toggle.GetActive()) return false;
        toggle.SetActive(false);
        return true;
    }

    public void SetPlaceholder(string newPlaceholder)
    {
        placeholder = newPlaceholder;
        Fit();
    }

    private void SetSearchVisible(bool visible)
    {
        field.SetCanTarget(visible);
        if (visible)
        {
            Fit();
            field.SetRevealChild(true);
            Entry.GrabFocus();
        }
        else
        {
            field.SetRevealChild(false);
            secondLine.SetContentHeight(0);
            Entry.SetText("");
            toggle.GrabFocus();
        }
    }

    /// <summary>At most one fit per layout pass; never perform an engine request from here.</summary>
    private void QueueFit()
    {
        if (fitQueued || !toggle.GetActive())
        {
            return;
        }

        fitQueued = true;
        GLib.Functions.IdleAdd(GLib.Constants.PRIORITY_HIGH_IDLE, () =>
        {
            fitQueued = false;
            Fit();
            return false;
        });
    }

    private void Fit()
    {
        if (!toggle.GetActive() || overlay.GetWidth() <= 2 * Gap ||
            !firstAction.TranslateCoordinates(overlay, 0, 0, out var actionLeft, out _))
        {
            return;
        }

        var width = overlay.GetWidth();
        var title = header.GetTitleWidget()!;
        var titleEnd = (width + title.GetWidth()) / 2;
        var available = (int)actionLeft - titleEnd - 2 * Gap;
        var below = available < MinimumSearchWidth;
        var fieldWidth = below ? width - 2 * Gap : Math.Min(MaximumSearchWidth, available);
        var rightInset = below ? Gap : width - (int)actionLeft + Gap;
        Entry.SetPlaceholderText(fieldWidth < 265 ? "Search" : placeholder);
        Entry.Measure(Gtk.Orientation.Vertical, fieldWidth, out _, out var height, out _, out _);
        secondLine.SetContentHeight(below ? height + Gap : 0);
        field.SetMarginStart(width - fieldWidth - rightInset);
        field.SetMarginEnd(rightInset);
        field.SetMarginTop(below ? header.GetAllocatedHeight() : 0);
        field.SetMarginBottom(below ? Gap : 0);
    }
}
