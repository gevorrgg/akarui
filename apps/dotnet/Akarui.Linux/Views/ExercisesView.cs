using System.Text.Json;
using System.Text.Json.Nodes;
using Akarui.Linux.Controls;
using Akarui.Linux.Services;
using Akarui.Shared;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views;

/// <summary>
/// Exercises as on the Mac: one column that lists what can be started (the session types, the JLPT
/// levels, liked exercises, then the library of exercises by kind); every row starts its session at
/// once. The gear opens Exercise Settings as a page of its own, and Back returns here.
/// </summary>
public sealed class ExercisesView(AppState app, INavigator navigator) : AppView(app, navigator)
{
    private const int PageWidth = 680;

    /// <summary>A kind turned back on starts with a modest weight, which the learner can then move.</summary>
    private const int ShareWhenTurnedOn = 15;

    private static readonly Dictionary<int, string> LevelDetails = new()
    {
        [5] = "The first kanji, for everyday basics",
        [4] = "Kanji of daily life and simple texts",
        [3] = "Kanji for everyday reading and conversation",
        [2] = "Kanji of newspapers, work and general writing",
        [1] = "The full set for advanced reading",
    };

    private static readonly Dictionary<int, string> LevelColors = new() { [5] = "green", [4] = "teal", [3] = "blue", [2] = "indigo", [1] = "purple" };

    private readonly Adw.NavigationView navigation = Adw.NavigationView.New();
    private readonly Gtk.Box homeColumn = Ui.Column(24);
    private ProfilesState profiles = null!;
    private List<ExerciseInfo> exercises = [];
    private IReadOnlyList<SettingsSection> learningSections = [];
    private IReadOnlyList<NamedChoice> categories = [];
    private bool homeIsStale;

    public override string Title => "Exercises";

    public override async Task LoadAsync()
    {
        await ReloadStateAsync();
        navigation.Add(CreateHomePage());
        // Back on the list: likes, the session type in use and its kinds may have changed meanwhile.
        navigation.OnPopped += (_, _) =>
        {
            if (navigation.GetVisiblePage()?.GetTag() == "home")
            {
                _ = RefreshHomeAsync();
            }
        };
        SetContentWithoutHeader(navigation);
    }

    private async Task ReloadStateAsync()
    {
        profiles = await App.Engine.SendAsync<ProfilesState>("profiles");
        exercises = await App.Engine.SendAsync<List<ExerciseInfo>>("exercises");
        var settings = await App.Engine.SendAsync<SettingsState>("settings");
        learningSections = settings.Sections.Where(section => section.IsForLearning).ToList();
        var active = await App.Engine.SendAsync("profile.get", new { id = profiles.ActiveProfileId });
        categories = active.GetProperty("categories").Deserialize<List<NamedChoice>>(AkaruiJson.Options) ?? [];
    }

    private async Task RefreshHomeAsync()
    {
        if (!homeIsStale)
        {
            return;
        }

        try
        {
            await ReloadStateAsync();
            homeIsStale = false;
            FillHome();
        }
        catch (Exception error)
        {
            await Navigator.ShowErrorAsync("Exercises could not be shown again", error);
        }
    }

    private string ActiveName => profiles.Profiles.FirstOrDefault(profile => profile.Id == profiles.ActiveProfileId)?.Name ?? "";

    /// <summary>The exercises of the script studied now.</summary>
    private IEnumerable<ExerciseInfo> Available => exercises.Where(exercise => exercise.SuitsScript);

    /// <summary>Liked first, then neither, then disliked; otherwise in the engine's order.</summary>
    private List<ExerciseInfo> ExercisesIn(string category) =>
        Available.Where(exercise => exercise.Category == category)
            .Select((exercise, index) => (exercise, index))
            .OrderBy(entry => entry.exercise.Preference switch { "like" => 0, "dislike" => 2, _ => 1 })
            .ThenBy(entry => entry.index)
            .Select(entry => entry.exercise)
            .ToList();

    // The list

    private Adw.NavigationPage CreateHomePage()
    {
        var header = Navigator.CreateHeaderBar("Exercises");
        var settingsButton = Ui.IconButton("emblem-system-symbolic", "Exercise Settings", () => navigation.Push(CreateSettingsPage()));
        header.PackEnd(settingsButton);

        FillHome();

        var toolbar = Adw.ToolbarView.New();
        toolbar.AddTopBar(header);
        toolbar.SetContent(Ui.Page(homeColumn, PageWidth));

        var page = Adw.NavigationPage.New(toolbar, "Exercises");
        page.SetTag("home");

        return page;
    }

    private void FillHome()
    {
        Ui.RemoveAllChildren(homeColumn);

        var sessions = Group("Sessions");

        foreach (var profile in profiles.Profiles)
        {
            var badge = profile.Id == profiles.ActiveProfileId ? "Start Learning" : null;
            var focus = new SessionFocus(ProfileId: profile.Id);
            sessions.Add(LaunchRow(SessionTypeIcon(profile.Id), profile.Name, profile.Description, badge, () => Navigator.StartSession(focus: focus)));
        }

        homeColumn.Append(Section(sessions, $"Start Learning uses {ActiveName}. Change it in Exercise Settings."));

        var levels = Group("JLPT");

        foreach (var level in new[] { 5, 4, 3, 2, 1 })
        {
            var focus = new SessionFocus(Level: level);
            levels.Add(LaunchRow(TextIcon(level.ToString(), LevelColors[level]), $"JLPT N{level}", LevelDetails[level], null, () => Navigator.StartSession(focus: focus)));
        }

        homeColumn.Append(Section(levels, $"Only the kanji of that level, new and known, in the mix of {ActiveName}."));

        var favorites = Available.Where(exercise => exercise.Preference == "like").ToList();

        if (favorites.Count > 0)
        {
            var group = Group("Favorites");

            foreach (var exercise in favorites)
            {
                group.Add(ExerciseLaunchRow(exercise));
            }

            homeColumn.Append(Section(group, "Liked exercises come up more often in mixed sessions."));
        }

        var library = Group("Library");

        foreach (var category in categories)
        {
            var inCategory = ExercisesIn(category.Value);

            if (inCategory.Count == 0)
            {
                continue;
            }

            var row = Adw.ActionRow.New();
            row.SetTitle(Ui.Escape(category.Label));
            row.SetSubtitle(Ui.Escape(category.Description));
            row.AddPrefix(CategoryIcon(category.Value));
            var count = Ui.Muted(inCategory.Count.ToString(System.Globalization.CultureInfo.CurrentCulture));
            count.AddCssClass("numeric");
            row.AddSuffix(count);
            row.AddSuffix(Gtk.Image.NewFromIconName(Ui.Icons.Next));
            row.SetActivatable(true);
            var shown = category;
            row.OnActivated += (_, _) => navigation.Push(CreateCategoryPage(shown));
            library.Add(row);
        }

        homeColumn.Append(library);
    }

    /// <summary>One kind of exercise: a row that starts a session of all of them, then each exercise, liked ones first.</summary>
    private Adw.NavigationPage CreateCategoryPage(NamedChoice category)
    {
        var practice = Adw.PreferencesGroup.New();
        var focus = new SessionFocus(Category: category.Value);
        practice.Add(LaunchRow(CategoryIcon(category.Value), $"Practice {category.Label}", category.Description, null, () => Navigator.StartSession(focus: focus)));

        var list = Group("Exercises");

        foreach (var exercise in ExercisesIn(category.Value))
        {
            list.Add(ExerciseLaunchRow(exercise));
        }

        var column = Ui.Column(24, practice, Section(list, "Click an exercise to practise only it. A heart brings it up more often in mixed sessions, a thumbs-down less often."));

        return SubPage(category.Label, column);
    }

    private static Adw.NavigationPage SubPage(string title, Gtk.Widget content)
    {
        var header = Adw.HeaderBar.New();
        header.SetTitleWidget(Adw.WindowTitle.New(title, ""));
        var toolbar = Adw.ToolbarView.New();
        toolbar.AddTopBar(header);
        toolbar.SetContent(Ui.Page(content, PageWidth));

        return Adw.NavigationPage.New(toolbar, title);
    }

    private static Adw.PreferencesGroup Group(string title)
    {
        var group = Adw.PreferencesGroup.New();
        group.SetTitle(Ui.Escape(title));

        return group;
    }

    /// <summary>A group with a note under it, as the Mac's sections have.</summary>
    private static Gtk.Box Section(Gtk.Widget group, string footer)
    {
        var note = Ui.Muted(footer, "caption-text");
        note.SetMarginStart(4);

        return Ui.Column(8, group, note);
    }

    /// <summary>A row that starts something when clicked: its icon, what it is, a badge, and a play sign.</summary>
    private static Adw.ActionRow LaunchRow(Gtk.Widget icon, string title, string detail, string? badge, Action start)
    {
        var row = Adw.ActionRow.New();
        row.SetTitle(Ui.Escape(title));
        row.SetSubtitle(Ui.Escape(detail));
        row.AddPrefix(icon);

        if (badge is not null)
        {
            var badgeLabel = Gtk.Label.New(badge);
            badgeLabel.AddCssClass("launch-badge");
            badgeLabel.SetValign(Gtk.Align.Center);
            row.AddSuffix(badgeLabel);
        }

        var play = Gtk.Image.NewFromIconName(Ui.Icons.Play);
        play.AddCssClass("launch-play");
        play.SetPixelSize(12);
        row.AddSuffix(play);
        row.SetActivatable(true);
        row.SetTooltipText($"Start {title}");
        row.OnActivated += (_, _) => start();

        return row;
    }

    /// <summary>One exercise: clicked, it starts a session of only it; beside it, the heart and the thumbs-down.</summary>
    private Adw.ActionRow ExerciseLaunchRow(ExerciseInfo exercise)
    {
        var row = Adw.ActionRow.New();
        row.SetTitle(Ui.Escape(exercise.Name));

        var detail = exercise.CanBeHeard
            ? exercise.Description.Length > 0 ? exercise.Description : exercise.Trains
            : "Needs a Japanese voice on this device";
        row.SetSubtitle(Ui.Escape(detail));

        if (exercise.CanBeHeard)
        {
            row.SetActivatable(true);
            row.SetTooltipText($"Start {exercise.Name}");
            var focus = new SessionFocus(ExerciseId: exercise.Id);
            row.OnActivated += (_, _) => Navigator.StartSession(focus: focus);
        }

        var like = PreferenceButton("akarui-heart", "Like", "liked");
        var dislike = PreferenceButton("akarui-dislike", "Dislike", "disliked");
        var preference = exercise.Preference;

        void Show()
        {
            ShowPreference(like, "akarui-heart", "Like", "liked", preference == "like", exercise.Name);
            ShowPreference(dislike, "akarui-dislike", "Dislike", "disliked", preference == "dislike", exercise.Name);
        }

        async Task PreferAsync(string chosen)
        {
            var previous = preference;
            preference = preference == chosen ? "neutral" : chosen;
            Show();

            try
            {
                exercises = await App.Engine.SendAsync<List<ExerciseInfo>>("exercise.prefer", new { id = exercise.Id, preference });
                homeIsStale = true;
            }
            catch (Exception error)
            {
                preference = previous;
                Show();
                await Navigator.ShowErrorAsync($"How you like “{exercise.Name}” could not be saved", error);
            }
        }

        like.OnClicked += (_, _) => _ = PreferAsync("like");
        dislike.OnClicked += (_, _) => _ = PreferAsync("dislike");
        Show();
        row.AddSuffix(Ui.Row(2, like, dislike));

        return row;
    }

    private static Gtk.Button PreferenceButton(string icon, string label, string chosenClass)
    {
        var button = Gtk.Button.NewFromIconName($"{icon}-symbolic");
        button.AddCssClass("flat");
        button.AddCssClass("circular");
        button.AddCssClass("preference");
        button.SetValign(Gtk.Align.Center);

        return button;
    }

    private static void ShowPreference(Gtk.Button button, string icon, string label, string chosenClass, bool isChosen, string exerciseName)
    {
        button.SetIconName(isChosen ? $"{icon}-filled-symbolic" : $"{icon}-symbolic");
        button.SetTooltipText(isChosen ? $"{label}d “{exerciseName}”. Click to undo." : $"{label} “{exerciseName}”");

        if (isChosen)
        {
            button.AddCssClass(chosenClass);
        }
        else
        {
            button.RemoveCssClass(chosenClass);
        }
    }

    // Icons: the small coloured squares before a row, as in the Mac's System Settings.

    private static Gtk.Widget IconTile(Gtk.Widget content, string color)
    {
        var tile = Gtk.CenterBox.New();
        tile.SetCenterWidget(content);
        tile.AddCssClass("exercise-icon");
        tile.AddCssClass(color);
        tile.SetValign(Gtk.Align.Center);

        return tile;
    }

    private static Gtk.Widget SymbolIcon(string name, string color)
    {
        var image = Gtk.Image.NewFromIconName($"akarui-{name}-symbolic");
        image.SetPixelSize(14);

        return IconTile(image, color);
    }

    private static Gtk.Widget TextIcon(string text, string color) => IconTile(Gtk.Label.New(text), color);

    private static Gtk.Widget SessionTypeIcon(string id) => id switch
    {
        "smart" => SymbolIcon("sparkles", "blue"),
        "writer" => SymbolIcon("write", "orange"),
        "reader" => SymbolIcon("book", "teal"),
        "listener" => SymbolIcon("hearing", "pink"),
        "five-way" => SymbolIcon("shuffle", "purple"),
        "rescue" => SymbolIcon("target", "red"),
        _ => SymbolIcon("tune", "gray"),
    };

    private static Gtk.Widget CategoryIcon(string category) => category switch
    {
        "recognition" => SymbolIcon("eye", "indigo"),
        "reading" => SymbolIcon("book", "teal"),
        "writing" => SymbolIcon("write", "orange"),
        "listening" => SymbolIcon("hearing", "pink"),
        "vocabulary" => SymbolIcon("chat", "green"),
        "structure" => SymbolIcon("grid", "brown"),
        "recall" => SymbolIcon("mind", "purple"),
        _ => SymbolIcon("tune", "gray"),
    };

    // Exercise Settings

    /// <summary>
    /// Everything that shapes automatic sessions, on one page: which session type Start Learning uses,
    /// its length, its kinds and their weights, its exercises, how likes and dislikes count, and the
    /// settings of every session.
    /// </summary>
    private Adw.NavigationPage CreateSettingsPage()
    {
        var column = Ui.Column(24, Ui.Muted("Getting ready…"));
        var page = SubPage("Exercise Settings", column);
        _ = FillSettingsAsync(column);

        return page;
    }

    private async Task FillSettingsAsync(Gtk.Box column)
    {
        SessionTypeEditing editing;
        JsonElement values;
        SettingsView settingsView;
        var sections = new List<Gtk.Widget>();

        try
        {
            profiles = await App.Engine.SendAsync<ProfilesState>("profiles");
            var detailJson = await App.Engine.SendAsync("profile.get", new { id = profiles.ActiveProfileId });
            editing = new SessionTypeEditing(App.Engine, detailJson, saved: () => homeIsStale = true, failed: Navigator.ShowErrorAsync);
            values = (await App.Engine.SendAsync("settings")).GetProperty("values").Clone();
            settingsView = new SettingsView(App, Navigator);

            foreach (var section in learningSections)
            {
                var group = await settingsView.CreateLearningSectionAsync(section.Id);

                if (group is Adw.PreferencesGroup preferences)
                {
                    preferences.SetTitle(Ui.Escape(section.Title));
                }

                sections.Add(group);
            }
        }
        catch (Exception error)
        {
            await Navigator.ShowErrorAsync("Exercise Settings could not be opened", error);

            return;
        }

        Ui.RemoveAllChildren(column);
        var activeId = profiles.ActiveProfileId;

        // Session type
        var typeGroup = Group("Session Type");
        var activeIndex = profiles.Profiles.ToList().FindIndex(profile => profile.Id == activeId);
        var typeChoices = profiles.Profiles.Select(profile => new NamedChoice(profile.Id, profile.Name)).ToList();
        typeGroup.Add(ComboRow("Start Learning Uses", typeChoices, activeId, id => _ = ActivateAsync(id, column)));

        if (!editing.IsBuiltIn)
        {
            var nameRow = Adw.EntryRow.New();
            nameRow.SetTitle("Name");
            nameRow.SetText(editing.Text("name", ""));
            nameRow.SetShowApplyButton(true);
            nameRow.OnApply += async (_, _) =>
            {
                var name = nameRow.GetText().Trim();

                if (name.Length > 0)
                {
                    await editing.SaveAsync(profile => profile["name"] = name, "The session type could not be renamed");
                    profiles = await App.Engine.SendAsync<ProfilesState>("profiles");
                }
            };
            typeGroup.Add(nameRow);
        }

        var copy = Ui.QuietButton("Make a Copy", () => _ = CopyAsync(activeId, column));
        copy.RemoveCssClass("pill");
        var typeButtons = Ui.Row(8, copy);

        if (!editing.IsBuiltIn)
        {
            var delete = Ui.QuietButton("Delete…", () => _ = DeleteAsync(activeId, editing.Text("name", ""), column));
            delete.RemoveCssClass("pill");
            delete.AddCssClass("destructive-action");
            typeButtons.Append(delete);
        }

        typeButtons.SetHalign(Gtk.Align.End);
        column.Append(Section(Ui.Column(12, typeGroup, typeButtons), "Start Learning uses this session type, and the settings below belong to it. Each session type keeps its own."));

        // Session
        var session = Group("Session");
        session.Add(SpinRow("Questions", "", editing.Number("questionCount", 20), 5, 100, 5, value =>
            _ = editing.SaveAsync(profile => profile["questionCount"] = value, "The length could not be changed")));
        session.Add(ComboRow("Difficulty", editing.Choices("difficulty"), editing.Text("difficulty", "adaptive"), value =>
            _ = editing.SaveAsync(profile => profile["difficulty"] = value, "The difficulty could not be changed")));
        session.Add(SliderRow("Recall from Memory", "Low: mostly choosing from options. High: mostly answering with nothing to choose from.",
            editing.Number("recallShare", 50), 0, 10, value => $"{value}%", value =>
                _ = editing.SaveAsync(profile => profile["recallShare"] = value, "Recall from memory could not be changed")));
        session.Add(SwitchRow("Lean toward Weak Skills", "Moves the mix toward what you forget", editing.Flag("adaptsToWeakSkills"), isOn =>
            _ = editing.SaveAsync(profile => profile["adaptsToWeakSkills"] = isOn, "The mix could not be changed")));
        var sourceLabel = editing.Choices("source").FirstOrDefault(choice => choice.Value == editing.Text("source", "new-and-known"))?.Label ?? "";
        session.Add(LinkRow("Characters", "Which ones, in which order, and which skills", sourceLabel, () =>
        {
            var characters = Ui.Column(18);
            FillCharacters(characters, editing);
            navigation.Push(SubPage("Characters", characters));
        }));
        column.Append(session);

        // Categories and their weights
        var weights = Group("Selection Weights");
        var weightsSection = Section(weights, "How much of a session each category takes. The weights are relative; the percentage is the part of a session.");

        void FillWeights()
        {
            foreach (var row in weightRows)
            {
                weights.Remove(row);
            }

            weightRows.Clear();

            foreach (var category in editing.Categories.Where(category => editing.Share(category.Value) > 0))
            {
                var value = category.Value;
                var row = SliderRow(category.Label, "", editing.Share(value), 5, 5, share => editing.DescribeShare(value, share), share =>
                    _ = editing.SaveAsync(profile => SessionTypeEditing.SetEntry(profile, "categoryShares", value, share), "The weights could not be changed"));
                weights.Add(row);
                weightRows.Add(row);
            }

            weightsSection.SetVisible(weightRows.Count > 0);
        }

        var kinds = Group("Categories");

        foreach (var category in editing.Categories)
        {
            var value = category.Value;
            var label = category.Label;
            var row = SwitchRow(label, category.Description, editing.Share(value) > 0, isOn => _ = ToggleCategoryAsync(isOn));
            row.AddPrefix(CategoryIcon(value));
            kinds.Add(row);

            async Task ToggleCategoryAsync(bool isOn)
            {
                await editing.SaveAsync(profile => SessionTypeEditing.SetEntry(profile, "categoryShares", value, isOn ? ShareWhenTurnedOn : 0),
                    isOn ? $"{label} could not be turned on" : $"{label} could not be turned off");
                FillWeights();
            }
        }

        column.Append(Section(kinds, "A category that is off never comes up in this session type. You can still practise it from the library."));
        FillWeights();
        column.Append(weightsSection);

        // Individual exercises
        var individual = Group("Individual Exercises");
        Adw.ActionRow? exercisesRow = null;
        exercisesRow = LinkRow("Exercises", "Each one on or off, how often it comes, and how many times at least", ExercisesSummary(editing), () =>
        {
            var list = Ui.Column(18);
            FillExercises(list, editing);
            var page = SubPage("Exercises", list);
            page.OnHidden += (_, _) => SetLinkValue(exercisesRow!, ExercisesSummary(editing));
            navigation.Push(page);
        });
        individual.Add(exercisesRow);
        column.Append(Section(individual, "An exercise that is off is left out of automatic sessions, but stays in the library, where you can still start it yourself."));

        // Likes and dislikes
        var exerciseValues = values.TryGetProperty("exercises", out var stored) ? stored : default;
        var favorsLiked = exerciseValues.ValueKind != JsonValueKind.Object || !exerciseValues.TryGetProperty("favorsLiked", out var favors) || favors.GetBoolean();
        var dislikedHandling = exerciseValues.ValueKind == JsonValueKind.Object && exerciseValues.TryGetProperty("dislikedHandling", out var handling) ? handling.GetString() ?? "less" : "less";
        var likes = Group("Likes and Dislikes");
        likes.Add(SwitchRow("Liked Exercises Come More Often", "Exercises with a heart get a higher priority", favorsLiked, isOn =>
            _ = ChangePreferencesAsync(new Dictionary<string, object?> { ["favorsLiked"] = isOn })));
        NamedChoice[] dislikedChoices = [new("less", "Come less often", "Exercises with a thumbs-down"), new("exclude", "Never come automatically", "Exercises with a thumbs-down")];
        var dislikedRow = ComboRow("Disliked Exercises", dislikedChoices, dislikedHandling, value =>
            _ = ChangePreferencesAsync(new Dictionary<string, object?> { ["dislikedHandling"] = value }));
        likes.Add(dislikedRow);
        column.Append(Section(likes, "These shape the automatic choice only. Exercises that are off stay off, and exercises a session type always includes stay in."));

        // Every session
        for (var index = 0; index < sections.Count; index++)
        {
            column.Append(index == 0 ? Section(sections[index], "This applies to every session, whichever its type.") : sections[index]);
        }
    }

    private readonly List<Gtk.Widget> weightRows = [];

    private async Task ChangePreferencesAsync(Dictionary<string, object?> changes)
    {
        try
        {
            await App.Engine.SendAsync("exercises.preferences", changes);
        }
        catch (Exception error)
        {
            await Navigator.ShowErrorAsync("How likes and dislikes count could not be changed", error);
        }
    }

    private string ExercisesSummary(SessionTypeEditing shown)
    {
        var available = exercises.Where(exercise => exercise.SuitsScript && exercise.CanBeHeard).ToList();
        var used = available.Count(exercise => shown.IsEnabled(exercise.Id));

        return $"{used} of {available.Count} on";
    }

    private async Task ActivateAsync(string id, Gtk.Box column)
    {
        try
        {
            await App.Engine.SendAsync("profile.activate", new { id });
            homeIsStale = true;
            weightRows.Clear();
            await FillSettingsAsync(column);
        }
        catch (Exception error)
        {
            await Navigator.ShowErrorAsync("The session type could not be chosen", error);
        }
    }

    private async Task CopyAsync(string id, Gtk.Box column)
    {
        try
        {
            var copied = await App.Engine.SendAsync("profile.copy", new { id });
            var copiedId = copied.GetProperty("profile").GetProperty("id").GetString()!;
            await ActivateAsync(copiedId, column);
        }
        catch (Exception error)
        {
            await Navigator.ShowErrorAsync("The session type could not be copied", error);
        }
    }

    private async Task DeleteAsync(string id, string name, Gtk.Box column)
    {
        var isConfirmed = await Navigator.ConfirmAsync($"Delete “{name}”?", "Start Learning then uses another session type. Your progress is not affected.", "Delete", isDestructive: true);

        if (!isConfirmed)
        {
            return;
        }

        try
        {
            await App.Engine.SendAsync("profile.delete", new { id });
            homeIsStale = true;
            weightRows.Clear();
            await FillSettingsAsync(column);
        }
        catch (Exception error)
        {
            await Navigator.ShowErrorAsync("The session type could not be deleted", error);
        }
    }

    /// <summary>Which characters a session takes, in which order, and what is practised about them.</summary>
    private static void FillCharacters(Gtk.Box column, SessionTypeEditing shown)
    {
        var group = Adw.PreferencesGroup.New();
        var source = shown.Text("source", "new-and-known");
        var custom = Adw.EntryRow.New();
        custom.SetTitle("Kanji");
        custom.SetText(shown.Text("customSymbols", ""));
        custom.SetShowApplyButton(true);
        custom.AddCssClass("japanese");
        custom.SetVisible(source == "custom");
        custom.OnApply += (_, _) => _ = shown.SaveAsync(profile => profile["customSymbols"] = custom.GetText(), "Your list of kanji could not be changed");

        group.Add(ComboRow("Take Them From", shown.Choices("source"), source, value =>
        {
            custom.SetVisible(value == "custom");
            _ = shown.SaveAsync(profile => profile["source"] = value, "Where characters come from could not be changed");
        }));
        group.Add(custom);
        group.Add(ComboRow("Order of New Ones", shown.Choices("order"), shown.Text("order", "recommended"), value =>
            _ = shown.SaveAsync(profile => profile["order"] = value, "The order could not be changed")));
        group.Add(SpinRow("Most Strokes", "0 means no limit", shown.Number("maximumStrokes", 0), 0, 24, 1, value =>
            _ = shown.SaveAsync(profile => profile["maximumStrokes"] = value, "The most strokes could not be changed")));
        group.Add(SwitchRow("Skip Mastered Ones", "", shown.Flag("skipsMastered"), isOn =>
            _ = shown.SaveAsync(profile => profile["skipsMastered"] = isOn, "Which characters come could not be changed")));
        column.Append(group);

        var skills = Adw.PreferencesGroup.New();
        skills.SetTitle("Skills");
        skills.SetDescription("What is practised about each character. At least one stays on.");
        var chips = Ui.WrappingRow(8);
        var buttons = new List<(string Value, Gtk.ToggleButton Button)>();
        var isUpdating = false;

        void ShowSkills()
        {
            isUpdating = true;
            var enabled = shown.Texts("enabledSkills");

            foreach (var (value, button) in buttons)
            {
                button.SetActive(enabled.Contains(value));
                button.SetSensitive(!(enabled.Count == 1 && enabled.Contains(value)));
            }

            isUpdating = false;
        }

        foreach (var skill in shown.Skills)
        {
            var button = Gtk.ToggleButton.NewWithLabel(skill.Label);
            button.AddCssClass("chip");
            button.SetTooltipText(skill.Description);
            var value = skill.Value;
            button.OnToggled += async (_, _) =>
            {
                if (isUpdating)
                {
                    return;
                }

                var chosenSkills = buttons.Where(entry => entry.Button.GetActive()).Select(entry => entry.Value).ToList();
                await shown.SaveAsync(profile => profile["enabledSkills"] = new JsonArray(chosenSkills.Select(skill => JsonValue.Create(skill)).ToArray<JsonNode?>()), "The skills could not be changed");
                ShowSkills();
            };
            buttons.Add((value, button));
            chips.Append(button);
        }

        ShowSkills();
        skills.Add(chips);
        column.Append(skills);
    }

    /// <summary>Every exercise of the session type, by kind: one line each, its options behind a button beside it.</summary>
    private void FillExercises(Gtk.Box column, SessionTypeEditing shown)
    {
        foreach (var category in shown.Categories)
        {
            var inCategory = exercises.Where(exercise => exercise.Category == category.Value && exercise.SuitsScript).ToList();

            if (inCategory.Count == 0)
            {
                continue;
            }

            var group = Adw.PreferencesGroup.New();
            group.SetTitle(Ui.Escape(category.Label));

            if (shown.Share(category.Value) == 0)
            {
                group.SetDescription(Ui.Escape($"{category.Label} is at 0 in the mix, so these are not asked."));
            }

            foreach (var exercise in inCategory)
            {
                group.Add(ExerciseRow(exercise, shown));
            }

            column.Append(group);
        }
    }

    /// <summary>One exercise: on or off, and, behind a button, how often and how many times at least.</summary>
    private Adw.ActionRow ExerciseRow(ExerciseInfo exercise, SessionTypeEditing shown)
    {
        var row = Adw.ActionRow.New();
        row.SetTitle(Ui.Escape(exercise.Name));

        var options = Ui.IconButton("emblem-system-symbolic", $"Options: {exercise.Name}", () => _ = ShowExerciseOptionsAsync(exercise, shown, row));
        options.SetValign(Gtk.Align.Center);

        var toggle = Gtk.Switch.New();
        toggle.SetValign(Gtk.Align.Center);
        toggle.SetSensitive(exercise.CanBeHeard);

        void Show()
        {
            var isOn = shown.IsEnabled(exercise.Id) && exercise.CanBeHeard;
            toggle.SetActive(isOn);
            options.SetVisible(isOn);
            row.SetSubtitle(Ui.Escape(ExerciseDetail(exercise, shown, isOn)));
        }

        Show();
        toggle.OnStateSet += (sender, args) =>
        {
            var turnsOn = args.State;

            if (turnsOn != (shown.IsEnabled(exercise.Id) && exercise.CanBeHeard))
            {
                _ = SaveAndShowAsync();
            }

            async Task SaveAndShowAsync()
            {
                await shown.SaveAsync(profile => SessionTypeEditing.SetEnabled(profile, exercise.Id, turnsOn), $"“{exercise.Name}” could not be changed");
                Show();
            }

            return false;
        };

        row.AddSuffix(options);
        row.AddSuffix(toggle);
        row.SetActivatableWidget(toggle);

        return row;
    }

    private static string ExerciseDetail(ExerciseInfo exercise, SessionTypeEditing shown, bool isOn)
    {
        if (!exercise.CanBeHeard)
        {
            return "Needs a Japanese voice on this device";
        }

        var parts = new List<string>();

        if (exercise.Trains.Length > 0)
        {
            parts.Add(exercise.Trains);
        }

        var frequency = shown.Frequency(exercise.Id);

        if (isOn && frequency != "normal" && shown.Choices("frequency").FirstOrDefault(choice => choice.Value == frequency) is { } chosenFrequency)
        {
            parts.Add(chosenFrequency.Label);
        }

        var count = shown.ExactCount(exercise.Id);

        if (isOn && count > 0)
        {
            parts.Add($"always {count}×");
        }

        return string.Join(" · ", parts);
    }

    private async Task ShowExerciseOptionsAsync(ExerciseInfo exercise, SessionTypeEditing shown, Adw.ActionRow row)
    {
        var dialog = Adw.Dialog.New();
        dialog.SetTitle(exercise.Name);
        dialog.SetContentWidth(420);

        var group = Adw.PreferencesGroup.New();
        group.SetDescription("Every session asks it at least that many times, whatever the mix.");
        group.Add(ComboRow("How Often", shown.Choices("frequency"), shown.Frequency(exercise.Id), value =>
            _ = shown.SaveAsync(profile => SessionTypeEditing.SetEntry(profile, "exerciseFrequencies", exercise.Id, value), $"How often “{exercise.Name}” comes could not be changed")));
        group.Add(SpinRow("Always Include", "0 means no minimum", shown.ExactCount(exercise.Id), 0, 50, 1, value =>
            _ = shown.SaveAsync(profile => SessionTypeEditing.SetEntry(profile, "exactQuestionCounts", exercise.Id, value), $"How often “{exercise.Name}” comes could not be changed")));
        group.SetMarginTop(6);
        group.SetMarginBottom(24);
        group.SetMarginStart(24);
        group.SetMarginEnd(24);

        var toolbar = Adw.ToolbarView.New();
        toolbar.AddTopBar(Adw.HeaderBar.New());
        toolbar.SetContent(group);
        dialog.SetChild(toolbar);

        var closed = new TaskCompletionSource();
        dialog.OnClosed += (_, _) => closed.TrySetResult();
        dialog.Present(Navigator.Window);
        await closed.Task;
        row.SetSubtitle(Ui.Escape(ExerciseDetail(exercise, shown, shown.IsEnabled(exercise.Id))));
    }

    // Rows

    /// <summary>A row that opens a page: what it is, and its current value beside the arrow.</summary>
    private static Adw.ActionRow LinkRow(string title, string detail, string value, Action open)
    {
        var row = Adw.ActionRow.New();
        row.SetTitle(Ui.Escape(title));
        row.SetSubtitle(Ui.Escape(detail));
        row.SetActivatable(true);
        var valueLabel = Ui.Muted(value);
        valueLabel.SetWrap(false);
        row.AddSuffix(valueLabel);
        row.AddSuffix(Gtk.Image.NewFromIconName(Ui.Icons.Next));
        row.OnActivated += (_, _) => open();
        linkValues.AddOrUpdate(row, valueLabel);

        return row;
    }

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Adw.ActionRow, Gtk.Label> linkValues = [];

    private static void SetLinkValue(Adw.ActionRow row, string value)
    {
        if (linkValues.TryGetValue(row, out var label))
        {
            label.SetText(value);
        }
    }

    private static Adw.SwitchRow SwitchRow(string title, string detail, bool isOn, Action<bool> change)
    {
        var row = Adw.SwitchRow.New();
        row.SetTitle(Ui.Escape(title));
        row.SetSubtitle(Ui.Escape(detail));
        row.SetActive(isOn);
        row.OnNotify += (_, args) =>
        {
            if (args.Pspec.GetName() == "active")
            {
                change(row.GetActive());
            }
        };

        return row;
    }

    private static Adw.SpinRow SpinRow(string title, string detail, int value, int minimum, int maximum, int step, Action<int> change)
    {
        var row = Adw.SpinRow.NewWithRange(minimum, maximum, step);
        row.SetTitle(Ui.Escape(title));
        row.SetSubtitle(Ui.Escape(detail));
        row.SetValue(value);
        var saved = value;
        uint timer = 0;

        // Saved when the value rests, not at every step of a held button.
        row.OnNotify += (_, args) =>
        {
            if (args.Pspec.GetName() != "value")
            {
                return;
            }

            if (timer != 0)
            {
                GLib.Functions.SourceRemove(timer);
            }

            timer = GLib.Functions.TimeoutAdd(GLib.Constants.PRIORITY_DEFAULT, 400, () =>
            {
                timer = 0;
                var current = (int)row.GetValue();

                if (current != saved)
                {
                    saved = current;
                    change(current);
                }

                return false;
            });
        };

        return row;
    }

    private static Adw.ComboRow ComboRow(string title, IReadOnlyList<NamedChoice> choices, string value, Action<string> change)
    {
        var row = Adw.ComboRow.New();
        row.SetTitle(Ui.Escape(title));
        row.SetModel(Gtk.StringList.New(choices.Select(choice => choice.Label).ToArray()));
        var chosenIndex = choices.ToList().FindIndex(choice => choice.Value == value);
        row.SetSelected((uint)Math.Max(0, chosenIndex));
        row.SetSubtitle(Ui.Escape(chosenIndex >= 0 ? choices[chosenIndex].Description : ""));
        row.OnNotify += (_, args) =>
        {
            if (args.Pspec.GetName() != "selected")
            {
                return;
            }

            var index = (int)row.GetSelected();

            if (index >= 0 && index < choices.Count && choices[index].Value != value)
            {
                value = choices[index].Value;
                row.SetSubtitle(Ui.Escape(choices[index].Description));
                change(value);
            }
        };

        return row;
    }

    /// <summary>A slider up to 100 that saves once it rests, with its value beside the title.</summary>
    private static Adw.PreferencesRow SliderRow(string title, string detail, int value, int minimum, int step, Func<int, string> format, Action<int> commit)
    {
        var valueLabel = Ui.Text(format(value));
        valueLabel.AddCssClass("numeric");
        valueLabel.SetValign(Gtk.Align.Center);

        var titleLabel = Ui.Text(title);
        titleLabel.SetHexpand(true);
        var heading = Ui.Row(12, titleLabel, valueLabel);
        var column = Ui.Column(2, heading);

        if (detail.Length > 0)
        {
            column.Append(Ui.Muted(detail, "caption-text"));
        }

        var scale = Gtk.Scale.NewWithRange(Gtk.Orientation.Horizontal, minimum, 100, step);
        scale.SetValue(value);
        scale.SetDrawValue(false);
        scale.SetTooltipText(title);
        Ui.PassScrollingOn(scale);
        column.Append(scale);
        column.SetMarginTop(10);
        column.SetMarginBottom(6);
        column.SetMarginStart(12);
        column.SetMarginEnd(12);

        var saved = value;
        uint timer = 0;
        scale.OnValueChanged += (_, _) =>
        {
            var current = (int)(Math.Round(scale.GetValue() / step) * step);
            valueLabel.SetText(format(current));

            if (timer != 0)
            {
                GLib.Functions.SourceRemove(timer);
            }

            timer = GLib.Functions.TimeoutAdd(GLib.Constants.PRIORITY_DEFAULT, 450, () =>
            {
                timer = 0;

                if (current != saved)
                {
                    saved = current;
                    commit(current);
                }

                return false;
            });
        };

        var row = Adw.PreferencesRow.New();
        row.SetTitle(Ui.Escape(title));
        row.SetActivatable(false);
        row.SetChild(column);

        return row;
    }
}
