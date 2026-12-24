using System.Globalization;
using System.Security;
using Akarui.Linux.Services;

namespace Akarui.Linux.Controls;

/// <summary>Small builders for the widgets every page uses, so pages read as what they show.</summary>
public static class Ui
{
    public const double CaptionSize = 13;
    public const double BodySize = 15;
    public const double BodyLargeSize = 17;
    public const double TitleSize = 22;
    public const double HeadlineSize = 28;

    public static class Icons
    {
        public const string Play = "media-playback-start-symbolic";
        public const string Speaker = "audio-volume-high-symbolic";
        public const string Close = "window-close-symbolic";
        public const string Undo = "edit-undo-symbolic";
        public const string Clear = "edit-clear-all-symbolic";
        public const string Hint = "dialog-information-symbolic";
        public const string Replay = "view-refresh-symbolic";
        public const string Search = "system-search-symbolic";
        public const string Add = "list-add-symbolic";
        public const string Back = "go-previous-symbolic";
        public const string Next = "go-next-symbolic";
        public const string Menu = "view-more-symbolic";
        public const string Calendar = "x-office-calendar-symbolic";
        public const string TextOptions = "akarui-text-size-symbolic";
        public const string Done = "object-select-symbolic";

        // The pages, all shipped in Assets/icons/hicolor/scalable/actions so that every desktop shows
        // the same ones: Material Symbols (Apache License 2.0), and 字 from KanjiVG for Cards.
        public const string Learn = "akarui-learn-symbolic";
        public const string Cards = "akarui-cards-symbolic";
        public const string Decks = "akarui-decks-symbolic";
        public const string Reading = "akarui-reading-symbolic";
        public const string Exercises = "akarui-exercises-symbolic";
        public const string Progress = "akarui-progress-symbolic";
        public const string Settings = "akarui-settings-symbolic";
    }

    /// <summary>
    /// The wheel over a slider scrolls the page, as everywhere else on it, rather than moving the
    /// slider: a long page is read by scrolling past its sliders. Dragging and keys still move it.
    /// </summary>
    public static void PassScrollingOn(Gtk.Widget slider)
    {
        var scrolling = Gtk.EventControllerScroll.New(Gtk.EventControllerScrollFlags.Vertical);
        scrolling.SetPropagationPhase(Gtk.PropagationPhase.Capture);
        scrolling.OnScroll += (_, args) =>
        {
            var parent = slider.GetParent();

            while (parent is not null and not Gtk.ScrolledWindow)
            {
                parent = parent.GetParent();
            }

            if (parent is Gtk.ScrolledWindow page)
            {
                var adjustment = page.GetVadjustment()!;
                var distance = scrolling.GetUnit() == Gdk.ScrollUnit.Wheel ? args.Dy * Math.Max(40, adjustment.GetPageSize() / 8) : args.Dy;
                adjustment.SetValue(Math.Clamp(adjustment.GetValue() + distance, adjustment.GetLower(), adjustment.GetUpper() - adjustment.GetPageSize()));
            }

            return true;
        };
        slider.AddController(scrolling);
    }

    // Text

    public static Gtk.Label Text(string text, params string[] cssClasses)
    {
        var label = Gtk.Label.New(text);
        label.SetWrap(true);
        label.SetWrapMode(Pango.WrapMode.WordChar);
        label.SetXalign(0);
        label.SetJustify(Gtk.Justification.Left);

        foreach (var cssClass in cssClasses)
        {
            label.AddCssClass(cssClass);
        }

        return label;
    }

    public static Gtk.Label Muted(string text, params string[] cssClasses)
    {
        var label = Text(text, cssClasses);
        label.AddCssClass("muted");

        return label;
    }

    public static Gtk.Label Heading(string text)
    {
        var label = Text(text, "title-text");
        label.SetMarginTop(8);

        return label;
    }

    public static Gtk.Label Centered(Gtk.Label label)
    {
        label.SetXalign(0.5f);
        label.SetJustify(Gtk.Justification.Center);
        label.SetHalign(Gtk.Align.Center);

        return label;
    }

    /// <summary>Japanese text in the learner's character font, at an exact pixel size.</summary>
    public static Gtk.Label Japanese(string text, Theme theme, double size, string? colorClass = null)
    {
        var label = Gtk.Label.New(null);
        label.SetMarkup(JapaneseMarkup(text, theme, size));
        label.SetWrap(true);
        label.SetWrapMode(Pango.WrapMode.Char);

        if (colorClass is not null)
        {
            label.AddCssClass(colorClass);
        }

        return label;
    }

    public static string JapaneseMarkup(string text, Theme theme, double size)
    {
        var fontDescription = FontDescription(theme.CharacterFamily, size);

        return $"<span font_desc=\"{fontDescription}\">{Escape(text)}</span>";
    }

    public static string FontDescription(string family, double size)
    {
        var pixels = Math.Round(size).ToString(CultureInfo.InvariantCulture);

        // The comma ends the family list, so that "SemiBold" stays part of "Klee One SemiBold"
        // instead of being read as a weight.
        return $"{family}, {FontSetup.GothicFamily}, {pixels}px";
    }

    public static string Escape(string text) => SecurityElement.Escape(text) ?? "";

    // Buttons

    public static Gtk.Button PrimaryButton(string label, Action onClick)
    {
        var button = Gtk.Button.NewWithLabel(label);
        button.AddCssClass("suggested-action");
        button.AddCssClass("pill");
        button.OnClicked += (_, _) => onClick();

        return button;
    }

    public static Gtk.Button QuietButton(string label, Action onClick)
    {
        var button = Gtk.Button.NewWithLabel(label);
        button.AddCssClass("pill");
        button.OnClicked += (_, _) => onClick();

        return button;
    }

    public static Gtk.Button TextButton(string label, Action onClick)
    {
        var button = Gtk.Button.NewWithLabel(label);
        button.AddCssClass("flat");
        button.AddCssClass("accent-text");
        button.OnClicked += (_, _) => onClick();

        return button;
    }

    public static Gtk.Button IconButton(string iconName, string tooltip, Action onClick)
    {
        var button = Gtk.Button.NewFromIconName(iconName);
        button.AddCssClass("flat");
        button.AddCssClass("circular");
        button.SetTooltipText(tooltip);
        button.OnClicked += (_, _) => onClick();

        return button;
    }

    /// <summary>A button with an icon and a label side by side.</summary>
    public static Gtk.Button ToolButton(string iconName, string label, Action onClick)
    {
        var content = Adw.ButtonContent.New();
        content.SetIconName(iconName);
        content.SetLabel(label);

        var button = Gtk.Button.New();
        button.SetChild(content);
        button.AddCssClass("pill");
        button.OnClicked += (_, _) => onClick();

        return button;
    }

    // Layout

    public static Gtk.Box Column(double spacing, params Gtk.Widget[] children)
    {
        var box = Gtk.Box.New(Gtk.Orientation.Vertical, (int)spacing);

        foreach (var child in children)
        {
            box.Append(child);
        }

        return box;
    }

    public static Gtk.Box Row(double spacing, params Gtk.Widget[] children)
    {
        var box = Gtk.Box.New(Gtk.Orientation.Horizontal, (int)spacing);

        foreach (var child in children)
        {
            box.Append(child);
        }

        return box;
    }

    /// <summary>
    /// Children placed left to right, continuing on the next line when there is no room. GTK's flow
    /// box measures its lines correctly only when it fills the width it is given, so it always does;
    /// with centersLines, each child is centred in its place on the line.
    /// </summary>
    public static Gtk.FlowBox WrappingRow(double spacing, bool centersLines = false)
    {
        var flow = Gtk.FlowBox.New();
        flow.SetSelectionMode(Gtk.SelectionMode.None);
        flow.SetColumnSpacing((uint)spacing);
        flow.SetRowSpacing((uint)spacing);
        flow.SetMaxChildrenPerLine(64);
        flow.SetHomogeneous(false);
        flow.SetHalign(Gtk.Align.Fill);
        flow.SetHexpand(true);

        return flow;
    }

    public static Gtk.Widget Divider()
    {
        var divider = Gtk.Separator.New(Gtk.Orientation.Horizontal);
        divider.SetMarginTop(4);
        divider.SetMarginBottom(4);

        return divider;
    }

    /// <summary>A scrolling page whose content is centred and no wider than the given width.</summary>
    public static Gtk.ScrolledWindow Page(Gtk.Widget content, int maximumWidth)
    {
        var clamp = Adw.Clamp.New();
        clamp.SetMaximumSize(maximumWidth);
        clamp.SetTighteningThreshold(maximumWidth);
        clamp.SetChild(content);
        clamp.SetMarginTop(24);
        clamp.SetMarginBottom(32);
        clamp.SetMarginStart(20);
        clamp.SetMarginEnd(20);

        var scroller = Gtk.ScrolledWindow.New();
        // Scrolling works by wheel, touch and keyboard; no scroll bar is drawn.
        scroller.SetPolicy(Gtk.PolicyType.Never, Gtk.PolicyType.External);
        scroller.SetChild(clamp);
        scroller.SetVexpand(true);
        scroller.SetHexpand(true);

        return scroller;
    }

    public static T WithMargins<T>(T widget, int top, int bottom = 0) where T : Gtk.Widget
    {
        widget.SetMarginTop(top);
        widget.SetMarginBottom(bottom);

        return widget;
    }

    public static void RemoveAllChildren(Gtk.Box box)
    {
        var child = box.GetFirstChild();

        while (child is not null)
        {
            var next = child.GetNextSibling();
            box.Remove(child);
            child = next;
        }
    }

    public static void RemoveAllChildren(Gtk.FlowBox flow) => flow.RemoveAll();
}
