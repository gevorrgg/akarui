using Akarui.Linux.Services;
using Akarui.Shared;

namespace Akarui.Linux.Controls;

/// <summary>
/// The list of pages on the left of the window, as on the Mac: a row with an icon and a title for
/// each page, under a header bar with the app's name. Choosing a row asks the window to show it.
/// </summary>
public sealed class PageSidebar
{
    private readonly Gtk.ListBox list = Gtk.ListBox.New();
    private readonly Gtk.ListBox footer = Gtk.ListBox.New();
    private readonly Gtk.ListBoxRow profile = Gtk.ListBoxRow.New();
    private readonly List<(string Name, Gtk.ListBoxRow Row)> rows = [];
    private Gtk.ListBoxRow? shownRow;
    private bool updatingSelection;

    /// <summary>
    /// Builds the sidebar with one row for each page.
    /// </summary>
    /// <param name="pages">The pages in the order shown: name, title and icon.</param>
    public PageSidebar(IEnumerable<(string Name, string Title, string Icon)> pages)
    {
        foreach (var (name, title, icon) in pages)
        {
            if (name == "profile")
            {
                profile.SetChild(Ui.Text(title));
                footer.Append(profile);
                rows.Add((name, profile));
            }
            else
            {
                AddRow(name, title, icon);
            }
        }

        foreach (var group in new[] { list, footer })
        {
            group.AddCssClass("navigation-sidebar");
            group.SetSelectionMode(Gtk.SelectionMode.Single);
            group.SetActivateOnSingleClick(true);
            group.OnRowActivated += (_, args) => OnRowChosen(args.Row);
            // A folding sidebar may move focus. An activation, not focus, chooses the page.
            group.OnRowSelected += (_, _) => RestoreSelection();
        }
        Widget = CreateSidebarWithHeader();
    }

    /// <summary>Called with the page's name when the learner chooses a row.</summary>
    public event Action<string>? PageChosen;

    public Gtk.Widget Widget { get; }

    /// <summary>Marks the row of the page shown, without treating it as the learner's choice.</summary>
    public void MarkPageAsShown(string page)
    {
        var row = rows.FirstOrDefault(entry => entry.Name == page).Row;

        if (row is null)
        {
            return;
        }

        shownRow = row;
        RestoreSelection();
    }

    private void RestoreSelection()
    {
        if (updatingSelection || shownRow is null) return;
        updatingSelection = true;
        if (shownRow == profile)
        {
            list.UnselectAll();
            footer.SelectRow(profile);
        }
        else
        {
            footer.UnselectAll();
            list.SelectRow(shownRow);
        }
        updatingSelection = false;
    }

    /// <summary>Only the row content changes on rename. Its selection and keyboard focus remain.</summary>
    public void ShowIdentity(LearnerIdentity identity, AvatarImage avatar)
    {
        var name = Ui.Text(identity.Name, "heading");
        name.SetWrap(false);
        name.SetEllipsize(Pango.EllipsizeMode.End);
        name.SetHexpand(true);
        name.SetWidthChars(4);
        var row = Ui.Row(10, avatar.Create(identity.Name, identity.Picture, 32), name);
        row.SetMarginStart(4);
        profile.SetChild(Ui.WithMargins(row, 4, 4));
        profile.SetTooltipText($"Profile · {identity.Name}");
    }

    private void AddRow(string name, string title, string iconName)
    {
        var icon = Gtk.Image.NewFromIconName(iconName);
        var label = Gtk.Label.New(title);
        label.SetXalign(0);
        var content = Gtk.Box.New(Gtk.Orientation.Horizontal, 12);
        content.Append(icon);
        content.Append(label);
        content.SetMarginTop(2);
        content.SetMarginBottom(2);
        content.SetMarginStart(4);

        var row = Gtk.ListBoxRow.New();
        row.SetChild(content);
        row.SetTooltipText(title);
        list.Append(row);
        rows.Add((name, row));
    }

    private void OnRowChosen(Gtk.ListBoxRow? row)
    {
        if (row is null)
        {
            return;
        }

        var chosenPage = rows.FirstOrDefault(entry => entry.Row == row).Name;

        if (chosenPage is not null)
        {
            PageChosen?.Invoke(chosenPage);
        }
    }

    private Adw.ToolbarView CreateSidebarWithHeader()
    {
        var scroller = Gtk.ScrolledWindow.New();
        scroller.SetPolicy(Gtk.PolicyType.Never, Gtk.PolicyType.Automatic);
        scroller.SetChild(list);
        scroller.SetVexpand(true);

        var header = Adw.HeaderBar.New();
        header.SetTitleWidget(Adw.WindowTitle.New("Akarui", ""));

        var sidebar = Adw.ToolbarView.New();
        sidebar.AddTopBar(header);
        sidebar.SetContent(scroller);
        sidebar.AddBottomBar(footer);

        return sidebar;
    }
}
