namespace Akarui.Linux.Controls;

/// <summary>Keep two pickers at their natural widths, centring each line when they have to wrap.</summary>
public sealed class SelectorPair
{
    private const int Gap = 12;
    private readonly Gtk.DrawingArea width = Gtk.DrawingArea.New();
    public Gtk.Box Row { get; } = Ui.Row(Gap);
    public Gtk.Box Widget { get; }

    /// <summary>Allow either group to compact independently before deciding whether to wrap.</summary>
    public Action<int>? FitGroups { get; set; }

    public SelectorPair()
    {
        Row.SetHalign(Gtk.Align.Center);
        // Do not impose the combined minimum width on the window. The viewport fits the row
        // vertically, and allows it to switch to two lines before the next frame is drawn.
        var viewport = Gtk.ScrolledWindow.New();
        viewport.SetPolicy(Gtk.PolicyType.External, Gtk.PolicyType.Never);
        viewport.SetPropagateNaturalHeight(true);
        viewport.SetChild(Row);
        width.SetHexpand(true);
        width.SetContentHeight(0);
        width.OnResize += (_, _) => GLib.Functions.IdleAdd(GLib.Constants.PRIORITY_HIGH_IDLE, () =>
        {
            Fit();

            return false;
        });
        Widget = Ui.Column(0, width, viewport);
    }

    public void Fit()
    {
        FitGroups?.Invoke(width.GetWidth());
        var first = Row.GetFirstChild();
        var second = first?.GetNextSibling();
        var wraps = first is not null && second is not null && second.GetVisible() &&
            NaturalWidth(first) + Gap + NaturalWidth(second) > width.GetWidth();
        Row.SetOrientation(wraps ? Gtk.Orientation.Vertical : Gtk.Orientation.Horizontal);
        Row.SetSpacing(wraps ? 8 : Gap);
    }

    private static int NaturalWidth(Gtk.Widget widget)
    {
        // The stack can still be interpolating the previous width when a second switch is requested.
        var target = (widget as Gtk.Stack)?.GetVisibleChild() ?? widget;
        target.Measure(Gtk.Orientation.Horizontal, -1, out _, out var natural, out _, out _);

        return natural;
    }
}
