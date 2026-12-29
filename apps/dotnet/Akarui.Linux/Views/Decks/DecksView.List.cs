using Akarui.Linux.Controls;
using Akarui.Shared;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views;

/// <summary>One virtual list for all five categories, user lessons and search results.</summary>
public sealed partial class DecksView
{
    private DeckLibrary? visiblePage;
    private Gtk.ScrolledWindow? visibleList;
    private Dictionary<Gtk.ListItem, (LessonListRow Row, Gtk.Widget Widget)> realised = [];

    private void RememberPosition()
    {
        if (visiblePage is not { } page || visibleList is not { } scroller || scroller.GetHeight() <= 0) return;
        var firstTop = double.PositiveInfinity;
        string? firstId = null;
        string? currentId = null;
        foreach (var (row, widget) in realised.Values)
        {
            if (!widget.GetMapped() || widget.GetHeight() <= 0
                || !widget.TranslateCoordinates(scroller, 0, 0, out _, out var top)
                || top >= scroller.GetHeight() || top + widget.GetHeight() <= 0) continue;
            if (row.Deck?.IsCurrent == true) currentId = row.Deck.Id;
            if (top < firstTop)
            {
                firstTop = top;
                firstId = row.Id;
            }
        }
        if (firstId is not null) App.Lessons.Remember(page, firstId, firstTop, currentId);
    }

    private void ShowRows(DeckLibrary page)
    {
        courseIndicator.Show(page.Overall);
        RememberPosition();
        var viewport = App.Lessons.Prepare(page, App.Preferences);
        var rows = viewport.Rows;
        var model = Gtk.StringList.New(rows.Select(row => row.Id).ToArray());
        var scroller = Gtk.ScrolledWindow.New();
        // A fading-out old list must never unbind a newly visible row with the same identifier.
        var bound = new Dictionary<Gtk.ListItem, (LessonListRow Row, Gtk.Widget Widget)>();
        var factory = Gtk.SignalListItemFactory.New();
        factory.OnBind += (_, args) =>
        {
            var listItem = (Gtk.ListItem)args.Object;
            var index = (int)listItem.GetPosition();
            var entry = rows[index];
            listItem.SetActivatable(!entry.IsTopic);
            listItem.SetFocusable(!entry.IsTopic);
            var widget = entry.Deck is { } deck
                ? LessonRow(deck, page.Results is not null, index == 0 || rows[index - 1].Deck is null,
                    index == rows.Count - 1 || rows[index + 1].Deck is null)
                : Heading(page, entry, CanChangeSection, ApplySection);
            bound[listItem] = (entry, widget);
            listItem.SetChild(widget);
        };
        factory.OnUnbind += (_, args) =>
        {
            var listItem = (Gtk.ListItem)args.Object;
            bound.Remove(listItem);
            listItem.SetChild(null);
        };

        var list = Gtk.ListView.New(Gtk.NoSelection.New(model), factory);
        list.AddCssClass("lesson-library");
        scroller.SetPolicy(Gtk.PolicyType.Never, Gtk.PolicyType.Automatic);
        scroller.SetChild(list);
        scroller.SetVexpand(true);
        scroller.SetHexpand(true);
        var clamp = Adw.Clamp.New();
        clamp.SetMaximumSize(820);
        clamp.SetTighteningThreshold(820);
        clamp.SetMarginStart(16);
        clamp.SetMarginEnd(16);
        clamp.SetChild(scroller);

        realised = bound;
        visibleList = scroller;
        visiblePage = page;
        PositionBeforeDisplay(scroller, list, viewport);
        Motion.CrossfadeTo(scriptHost, clamp, AnimateChanges);

        bool CanChangeSection() => !browser.IsLoading && scroller == visibleList && SearchText.Length == 0;

        void ApplySection(LessonListRow heading)
        {
            if (scroller != visibleList) return;
            var (first, count) = heading.ApplyDisclosure(rows);
            if (count == 0) return;
            var additions = heading.IsExpanded ? rows.Skip(first).Take(count).Select(row => row.Id).ToArray() : [];
            model.Splice((uint)first, heading.IsExpanded ? 0 : (uint)count, additions);
        }
    }

    /// <summary>GTK blocks adjustment updates inside allocation. Resolve the virtual anchor at high
    /// idle priority before paint, then refine it from the actual bound widget, never on later resizes.</summary>
    private void PositionBeforeDisplay(Gtk.ScrolledWindow scroller, Gtk.ListView list, LessonViewport viewport)
    {
        if (viewport.Rows.Count == 0 || viewport.Index == 0 && viewport.Top is null or 0) return;
        var adjustment = scroller.GetVadjustment()!;
        var positioned = false;
        adjustment.OnChanged += (_, _) =>
        {
            if (positioned || adjustment.GetPageSize() <= 0 || adjustment.GetUpper() <= 0) return;
            positioned = true;
            GLib.Functions.IdleAdd(GLib.Constants.PRIORITY_HIGH_IDLE, () =>
            {
                if (scroller != visibleList || viewport.Index >= viewport.Rows.Count) return false;
                var desiredTop = viewport.TargetTop(adjustment.GetPageSize());
                var target = viewport.Rows[viewport.Index];
                var widget = realised.Values.FirstOrDefault(pair => pair.Row == target).Widget;
                if (widget is not null && widget.GetHeight() > 0 && widget.TranslateCoordinates(scroller, 0, 0, out _, out var top))
                {
                    // Changing the adjustment only queues the next allocation. A second correction
                    // in this pass would measure the old coordinates and scroll twice.
                    adjustment.SetValue(adjustment.GetValue() + top - desiredTop);
                }
                else
                {
                    var estimatedHeight = adjustment.GetUpper() / viewport.Rows.Count;
                    adjustment.SetValue(estimatedHeight * viewport.Index - desiredTop);
                    list.ScrollTo((uint)viewport.Index, 0, null);
                }
                return false;
            });
        };
    }

    private Gtk.Widget LessonRow(DeckSummary deck, bool search, bool first, bool last)
    {
        // An Adw.ActionRow needs its own ListBox for keyboard activation. Only realised
        // rows own widgets, even when all 5,000 kanji are expanded at once.
        var box = Gtk.ListBox.New();
        box.SetOverflow(Gtk.Overflow.Hidden);
        box.SetSelectionMode(Gtk.SelectionMode.None);
        box.AddCssClass("lesson-row");
        if (first) box.AddCssClass("first");
        if (last) box.AddCssClass("last");
        box.Append(CreateDeckRow(deck, search));
        return box;
    }

    private Gtk.Widget Heading(DeckLibrary page, LessonListRow entry, Func<bool> canChange, Action<LessonListRow> apply)
    {
        if (entry.IsTopic) return TopicLabel(entry.Title);

        if (page.Results is { Count: 0 })
        {
            var status = Adw.StatusPage.New();
            status.SetIconName(Ui.Icons.Search);
            status.SetTitle(entry.Title);
            status.SetDescription(DeckWording.EmptySearch(page));
            return status;
        }

        var title = Ui.Text(entry.Title, "heading");
        title.SetHexpand(true);
        if (entry.Section is not { } section) return Ui.WithMargins(title, 20, 8);
        var disclosure = Gtk.Image.NewFromIconName(Ui.Icons.Next);
        disclosure.AddCssClass("lesson-arrow");
        var progress = Ui.Muted(section.HeaderProgress, "numeric");
        progress.SetWrap(false);
        if (section.IsCurrent) title.AddCssClass("accent-text");
        var button = Gtk.Button.New();
        button.AddCssClass("flat");
        button.AddCssClass("lesson-section");
        button.SetChild(Ui.Row(10, disclosure, title, progress));
        var (body, animate) = DisclosureBody(button, page, entry, apply);
        button.OnClicked += (_, _) =>
        {
            if (AnimateChanges) disclosure.AddCssClass("animated");
            else disclosure.RemoveCssClass("animated");
            if (!canChange()) return;
            entry.ChangeDisclosure();
            App.SavePreferences(App.Lessons.SaveExpansion(page, entry, App.Preferences));
            animate();
            UpdateDisclosure();
        };
        UpdateDisclosure();
        return body;

        void UpdateDisclosure()
        {
            if (entry.IsExpanded) disclosure.AddCssClass("expanded");
            else disclosure.RemoveCssClass("expanded");
            button.SetTooltipText(entry.DisclosureLabel);
        }
    }
}
