namespace Akarui.Linux.Controls;

/// <summary>
/// The list of pages on the left of the window, as on the Mac: a row with an icon and a title for
/// each page, under a header bar with the app's name. Choosing a row asks the window to show it.
/// </summary>
public sealed class PageSidebar
{
    private readonly Gtk.ListBox list = Gtk.ListBox.New();
    private readonly List<(string Name, Gtk.ListBoxRow Row)> rows = [];

    private Gtk.ListBoxRow? shownRow;

    /// <summary>
    /// Builds the sidebar with one row for each page.
    /// </summary>
    /// <param name="pages">The pages in the order shown: name, title and icon.</param>
    public PageSidebar(IEnumerable<(string Name, string Title, string Icon)> pages)
    {
        list.AddCssClass("navigation-sidebar");
        list.SetSelectionMode(Gtk.SelectionMode.Browse);

        foreach (var (name, title, icon) in pages)
        {
            AddRow(name, title, icon);
        }

        // A folded or unfolded Adwaita sidebar moves keyboard focus through adjacent rows.
        // Browse selection follows focus even without a click. Only an activation is navigation.
        list.SetActivateOnSingleClick(true);
        list.OnRowActivated += (_, args) => OnRowChosen(args.Row);
        list.OnRowSelected += (_, args) =>
        {
            if (shownRow is not null && args.Row != shownRow)
            {
                list.SelectRow(shownRow);
            }
        };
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
        list.SelectRow(row);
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

        return sidebar;
    }
}
