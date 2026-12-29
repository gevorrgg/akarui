using Akarui.Linux.Controls;
using Akarui.Linux.Services;
using Akarui.Shared;
using Akarui.Shared.Reading;

namespace Akarui.Linux.Views.Reading;

/// <summary>
/// Quick Reading: Find a Text picks the text of the library that suits the learner best now; each
/// further press skips previous suggestions until all matching texts have been shown.
/// </summary>
public sealed class QuickReadingPanel
{
    private readonly AppState app;
    private readonly ReadingState reading;
    private readonly Action<ReadingTextSummary> open;
    private readonly Gtk.Box result = Ui.Column(10);
    private readonly Gtk.Separator divider = Gtk.Separator.New(Gtk.Orientation.Horizontal);
    private readonly Gtk.Button findButton;
    private readonly Adw.ButtonContent findContent = Adw.ButtonContent.New();
    private bool isChoosing;

    public QuickReadingPanel(AppState app, ReadingState reading, Action<ReadingTextSummary> open)
    {
        this.app = app;
        this.reading = reading;
        this.open = open;

        findContent.SetIconName("edit-find-symbolic");
        findContent.SetLabel("Find a Text");
        findButton = Gtk.Button.New();
        findButton.SetChild(findContent);
        findButton.AddCssClass("suggested-action");
        findButton.AddCssClass("pill");
        findButton.SetHalign(Gtk.Align.Start);
        findButton.OnClicked += (_, _) => _ = FindAsync();

        var heading = Ui.Column(4, Ui.Text("Quick Reading", "title-text"), Ui.Muted("Picks a text from the library that suits what you know now."));
        divider.SetVisible(false);
        result.SetVisible(false);

        Widget = Ui.Column(14, heading, findButton, CreateMenus(), divider, result);
        Widget.AddCssClass("card");
        Widget.AddCssClass("quick-reading");

        reading.Suggestions.Restore(Choices);
        if (reading.Suggestions.HasResult)
        {
            ShowChoice();
        }
    }

    public Gtk.Box Widget { get; }

    private ReadingPreferences Choices => app.Preferences.Reading;

    private void Save(Func<ReadingPreferences, ReadingPreferences> change)
    {
        var updated = change(Choices);
        if (updated == Choices)
        {
            return;
        }

        app.SavePreferences(app.Preferences with { Reading = updated });
        reading.Suggestions.Restore(updated);
        findContent.SetLabel("Find a Text");
        findContent.SetIconName("edit-find-symbolic");
        divider.SetVisible(false);
        result.SetVisible(false);
    }

    private Gtk.Widget CreateMenus()
    {
        var categories = reading.Categories;
        var topic = Menu(["Any Topic", .. categories.Select(category => category.Name)],
            categories.ToList().FindIndex(category => category.Id == Choices.QuickCategory) + 1, "Topic",
            index => Save(choices => choices with { QuickCategory = index > 0 ? categories[index - 1].Id : "" }));

        var levels = ReadingLevels.All;
        var level = Menu(["Automatic difficulty", .. levels.Select(entry => entry.Label())],
            levels.ToList().FindIndex(entry => entry.Raw() == Choices.QuickLevel) + 1, "Difficulty",
            index => Save(choices => choices with { QuickLevel = index > 0 ? levels[index - 1].Raw() : -1 }));

        var lengths = Enum.GetValues<QuickReadingLength>();
        var length = Menu(lengths.Select(entry => entry == QuickReadingLength.Automatic ? "Automatic length" : entry.Label()).ToArray(),
            Array.IndexOf(lengths, QuickReadingLengths.FromRaw(Choices.QuickLength)), "Length",
            index => Save(choices => choices with { QuickLength = lengths[index].Raw() }));

        var scripts = Enum.GetValues<ReadingScript>();
        var script = Menu(scripts.Select(entry => entry == ReadingScript.Any ? "Any script" : entry.Label()).ToArray(),
            Array.IndexOf(scripts, ReadingScripts.FromRaw(Choices.QuickScript)), "Script",
            index => Save(choices => choices with { QuickScript = scripts[index].Raw() }));

        var menus = Ui.WrappingRow(8);
        menus.Append(topic);
        menus.Append(level);
        menus.Append(length);
        menus.Append(script);

        return menus;
    }

    private static Gtk.DropDown Menu(string[] labels, int chosen, string name, Action<int> choose)
    {
        var menu = Gtk.DropDown.NewFromStrings(labels);
        menu.SetSelected((uint)Math.Max(0, chosen));
        menu.SetTooltipText(name);
        menu.OnNotify += (_, args) =>
        {
            if (args.Pspec.GetName() == "selected")
            {
                choose((int)menu.GetSelected());
            }
        };

        return menu;
    }

    private async Task FindAsync()
    {
        var library = reading.Library;

        if (library is null || isChoosing)
        {
            return;
        }

        isChoosing = true;
        findButton.SetSensitive(false);
        result.SetOpacity(0.5);
        result.SetSensitive(false);

        try
        {
            var current = await reading.Suggestions.FindAsync(async (settings, skipped) =>
            {
                if (reading.Profile.Strengths.Count == 0)
                {
                    await reading.ReloadProfileAsync(app.Engine);
                }

                return await QuickReading.ChooseAsync(library, reading.Profile, reading.HistorySnapshot, settings, skipped);
            });
            if (current)
            {
                ShowChoice();
            }
        }
        finally
        {
            isChoosing = false;
            findButton.SetSensitive(true);
            result.SetOpacity(1);
            result.SetSensitive(true);
        }
    }

    private void ShowChoice()
    {
        var choice = reading.Suggestions.Choice;
        Ui.RemoveAllChildren(result);
        divider.SetVisible(true);
        result.SetVisible(true);

        if (choice is null)
        {
            findContent.SetLabel("Find a Text");
            result.Append(Ui.Muted("No text matches all these filters. Try Any Topic, a different level or Automatic length."));

            return;
        }

        findContent.SetLabel("Another Text");
        findContent.SetIconName(Ui.Icons.Replay);

        var text = choice.Text;
        var title = Ui.Japanese(text.Title, app.Theme, 24);
        title.SetXalign(0);
        var titleRow = Ui.Row(10, title, ReadingView.LevelBadge(text.Level));

        var about = new List<string> { text.IsHiraganaMode ? "Hiragana Only" : text.Author };

        if (reading.CategoryName(text.PrimaryCategory) is string category)
        {
            about.Add(category);
        }

        about.Add($"{text.ReadingMinutes} min");

        var excerpt = Ui.Japanese(text.Excerpt, app.Theme, 15);
        excerpt.SetXalign(0);
        excerpt.SetLines(2);
        excerpt.SetEllipsize(Pango.EllipsizeMode.End);

        var reasons = Ui.Column(2);

        foreach (var reason in choice.Reasons)
        {
            reasons.Append(Ui.Muted(reason, "caption-text"));
        }

        result.Append(Ui.Column(4, titleRow, Ui.Muted(string.Join(" · ", about))));
        result.Append(excerpt);
        result.Append(reasons);

        if (choice.IsHarderThanWanted)
        {
            var warning = Ui.Row(8, Gtk.Image.NewFromIconName("dialog-warning-symbolic"),
                Ui.Text("This may be more challenging than you prefer: it is the closest text the library has.", "caption-text"));
            result.Append(warning);
        }

        // The same colour as Find a Text, as on the Mac.
        var readButton = Ui.PrimaryButton("Read", () => open(text));
        readButton.SetHalign(Gtk.Align.Start);
        result.Append(readButton);
    }
}
