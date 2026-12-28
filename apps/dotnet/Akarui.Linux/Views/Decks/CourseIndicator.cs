using System.Runtime.InteropServices;
using Akarui.Linux.Controls;
using Akarui.Linux.Services;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views;

/// <summary>The same course-wide count stays next to the sidebar button as shelves change.</summary>
internal sealed partial class CourseIndicator
{
    private readonly Gtk.DrawingArea ring = Gtk.DrawingArea.New();
    private readonly Gtk.Label percent = Gtk.Label.New("");
    private readonly Gtk.Label detail = Ui.Text("");
    private readonly Theme theme;
    private OverallCourseProgress? shown;

    public Gtk.MenuButton Button { get; } = Gtk.MenuButton.New();

    public CourseIndicator(Theme theme)
    {
        this.theme = theme;
        ring.SetSizeRequest(17, 17);
        ring.SetValign(Gtk.Align.Center);
        ring.SetDrawFunc((_, context, width, height) => DrawRing(context, width, height));
        percent.AddCssClass("numeric");
        Button.AddCssClass("course-indicator");
        Button.SetChild(Ui.Row(4, ring, percent));
        Button.SetAlwaysShowArrow(false);
        Button.SetHasFrame(false);

        var content = Ui.Column(5, Ui.Text(OverallCourseProgress.Title, "heading"), detail);
        content.SetMarginStart(8);
        content.SetMarginEnd(8);
        content.SetMarginTop(6);
        content.SetMarginBottom(6);
        var popover = Gtk.Popover.New();
        popover.SetChild(content);
        Button.SetPopover(popover);
        Button.SetVisible(false);
    }

    public void Show(OverallCourseProgress? progress)
    {
        if (shown == progress) return;
        shown = progress;
        Button.SetVisible(progress is not null);
        if (progress is null) return;

        percent.SetText(progress.Label);
        detail.SetText($"{progress.Label} · {progress.Detail}");
        Button.SetTooltipText(progress.Announcement);
        using var label = new GObject.Value(progress.Announcement);
        SetAccessibleProperty(Button.Handle, 1, Gtk.AccessibleProperty.Label, label.Handle);
        ring.QueueDraw();
    }

    private void DrawRing(Cairo.Context context, int width, int height)
    {
        const double stroke = 2.5;
        var radius = (Math.Min(width, height) - stroke) / 2;
        if (radius <= 0) return;
        context.LineWidth = stroke;
        theme.Ghost.Use(context);
        context.Arc(width / 2.0, height / 2.0, radius, 0, Math.Tau);
        context.Stroke();

        if (shown is not { Percent: > 0 }) return;
        const double start = -Math.PI / 2;
        context.LineCap = Cairo.LineCap.Round;
        theme.Accent.Use(context);
        context.Arc(width / 2.0, height / 2.0, radius, start, start + Math.Tau * shown.Percent / 100);
        context.Stroke();
    }

    // GirCore 0.8.1 does not bind the GTK array setter. Pass a single property
    // and its GValue by reference; both native objects remain alive for the call.
    [LibraryImport("libgtk-4.so.1", EntryPoint = "gtk_accessible_update_property_value")]
    private static partial void SetAccessibleProperty(SafeHandle widget, int count,
        in Gtk.AccessibleProperty property, SafeHandle value);
}
