using System.Text.Json;
using System.Text.Json.Nodes;
using Akarui.Linux.Controls;
using Akarui.Linux.Services;
using Akarui.Shared;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views;

/// <summary>
/// What sessions ask and how, as on the Mac: the session types and the settings of every session, in
/// one list in two groups that say what they apply to. A session type is a short page; its mix, its
/// characters and its exercises each open a page of their own. The chosen item shows beside the list
/// where the window is wide, and over it where it is narrow.
/// </summary>
public sealed class ExercisesView(AppState app, INavigator navigator) : AppView(app, navigator)
{
    private readonly Adw.NavigationSplitView split = Adw.NavigationSplitView.New();
    private readonly Gtk.ListBox typesList = Gtk.ListBox.New();
    private readonly Gtk.ListBox sessionList = Gtk.ListBox.New();
    private readonly Gtk.Box searchResults = Ui.Column(18);
    private readonly Gtk.Box listGroups = Ui.Column(18);
    private readonly Gtk.SearchEntry searchEntry = Gtk.SearchEntry.New();
    private ProfilesState profiles = null!;
    private IReadOnlyList<ExerciseInfo> exercises = [];
    private IReadOnlyList<SettingsSection> learningSections = [];
    private string chosen = "";
    private Adw.NavigationView? detail;

    public override string Title => "Exercises";

    public override async Task LoadAsync()
    {
        await ReloadStateAsync();

        var breakpoints = Adw.BreakpointBin.New();
        breakpoints.SetSizeRequest(360, 300);
        var narrow = Adw.Breakpoint.New(Adw.BreakpointCondition.Parse("max-width: 720sp"));
        narrow.AddSetter(split, "collapsed", new GObject.Value(true));
        breakpoints.AddBreakpoint(narrow);
        breakpoints.SetChild(split);

        split.SetMinSidebarWidth(280);
        split.SetMaxSidebarWidth(340);
        split.SetSidebar(CreateListPage());
        ShowType(profiles.ActiveProfileId, showContent: false);
        SetContentWithoutHeader(breakpoints);
    }

    private async Task ReloadStateAsync()
    {
        profiles = await App.Engine.SendAsync<ProfilesState>("profiles");
        exercises = await App.Engine.SendAsync<List<ExerciseInfo>>("exercises");
        var settings = await App.Engine.SendAsync<SettingsState>("settings");
        learningSections = settings.Sections.Where(section => section.IsForLearning).ToList();
    }

    // The list

    private Adw.NavigationPage CreateListPage()
    {
        var header = Navigator.CreateHeaderBar("Exercises");

        searchEntry.SetPlaceholderText("Search exercises and settings");
        searchEntry.OnSearchChanged += (_, _) => ShowSearch(searchEntry.GetText().Trim());

        foreach (var list in new[] { typesList, sessionList })
        {
            list.AddCssClass("boxed-list");
            list.SetSelectionMode(Gtk.SelectionMode.None);
        }

        FillLists();

        var typesTitle = Ui.Text("Session Types", "heading");
        var typesNote = Ui.Muted("Start Learning uses the checked one. Each keeps its own length, mix and exercises.", "caption-text");
        var sessionTitle = Ui.Text("Every Session", "heading");
        var sessionNote = Ui.Muted("These apply to every session, whichever its type.", "caption-text");

        listGroups.Append(Ui.Column(8, typesTitle, typesList, typesNote));
        listGroups.Append(Ui.Column(8, sessionTitle, sessionList, sessionNote));
        searchResults.SetVisible(false);

        var column = Ui.Column(18, searchEntry, listGroups, searchResults);
        column.SetMarginTop(6);
        column.SetMarginBottom(24);
        column.SetMarginStart(12);
        column.SetMarginEnd(12);

        var scroller = Gtk.ScrolledWindow.New();
        scroller.SetPolicy(Gtk.PolicyType.Never, Gtk.PolicyType.Automatic);
        scroller.SetChild(column);
        scroller.SetVexpand(true);

        var toolbar = Adw.ToolbarView.New();
        toolbar.AddTopBar(header);
        toolbar.SetContent(scroller);

        return Adw.NavigationPage.New(toolbar, "Exercises");
    }

    private void FillLists()
    {
        typesList.RemoveAll();
        sessionList.RemoveAll();

        foreach (var profile in profiles.Profiles)
        {
            var id = profile.Id;
            var row = ListRow(profile.Name, profile.Description, isChecked: id == profiles.ActiveProfileId, isChosen: chosen == $"type:{id}");
            row.OnActivated += (_, _) => ShowType(id, showContent: true);
            typesList.Append(row);
        }

        foreach (var section in learningSections)
        {
            var id = section.Id;
            var row = ListRow(section.Title, "", isChecked: false, isChosen: chosen == $"settings:{id}");
            row.OnActivated += (_, _) => ShowSettings(id);
            sessionList.Append(row);
        }
    }

    private static Adw.ActionRow ListRow(string title, string detail, bool isChecked, bool isChosen)
    {
        var row = Adw.ActionRow.New();
        row.SetTitle(Ui.Escape(title));
        row.SetSubtitle(Ui.Escape(detail));
        row.SetActivatable(true);

        if (isChecked)
        {
            var check = Gtk.Image.NewFromIconName("object-select-symbolic");
            check.AddCssClass("accent-text");
            check.SetTooltipText("Used by Start Learning");
            row.AddSuffix(check);
        }

        if (isChosen)
        {
            row.AddCssClass("chosen-row");
        }

        row.AddSuffix(Gtk.Image.NewFromIconName(Ui.Icons.Next));

        return row;
    }

    private void ShowSearch(string query)
    {
        Ui.RemoveAllChildren(searchResults);
        var isSearching = query.Length > 0;
        listGroups.SetVisible(!isSearching);
        searchResults.SetVisible(isSearching);

        if (!isSearching)
        {
            return;
        }

        bool Matches(string text) => text.Contains(query, StringComparison.OrdinalIgnoreCase);

        var activeId = profiles.ActiveProfileId;
        var activeName = profiles.Profiles.FirstOrDefault(profile => profile.Id == activeId)?.Name ?? "";
        var foundExercises = exercises.Where(exercise => exercise.SuitsScript && (Matches(exercise.Name) || Matches(exercise.Trains) || Matches(exercise.CategoryName))).ToList();
        var foundSettings = learningSections.SelectMany(section => section.Settings
            .Where(setting => Matches(setting.Title) || Matches(setting.Description) || (setting.Control.Choices ?? []).Any(choice => Matches(choice.Label)))
            .Select(setting => (section, setting))).ToList();

        if (foundExercises.Count > 0)
        {
            var list = Gtk.ListBox.New();
            list.AddCssClass("boxed-list");
            list.SetSelectionMode(Gtk.SelectionMode.None);

            foreach (var exercise in foundExercises)
            {
                var row = ListRow(exercise.Name, exercise.CategoryName, false, false);
                row.OnActivated += (_, _) =>
                {
                    ShowType(activeId, showContent: true);
                    _ = PushTypePageAsync(activeId, "exercises");
                };
                list.Append(row);
            }

            searchResults.Append(Ui.Column(8, Ui.Text($"Exercises in {activeName}", "heading"), list));
        }

        if (foundSettings.Count > 0)
        {
            var list = Gtk.ListBox.New();
            list.AddCssClass("boxed-list");
            list.SetSelectionMode(Gtk.SelectionMode.None);

            foreach (var (section, setting) in foundSettings)
            {
                var row = ListRow(setting.Title, section.Title, false, false);
                var id = section.Id;
                row.OnActivated += (_, _) => ShowSettings(id);
                list.Append(row);
            }

            searchResults.Append(Ui.Column(8, Ui.Text("Every Session", "heading"), list));
        }

        if (foundExercises.Count == 0 && foundSettings.Count == 0)
        {
            searchResults.Append(Ui.Centered(Ui.Muted($"Nothing found for “{query}”.")));
        }
    }

    // The detail

    private void ShowContent(string place, Adw.NavigationPage root, bool showContent)
    {
        chosen = place;
        FillLists();
        detail = Adw.NavigationView.New();
        detail.Add(root);
        split.SetContent(Adw.NavigationPage.New(detail, root.GetTitle()));

        if (showContent)
        {
            split.SetShowContent(true);
        }
    }

    private void ShowSettings(string id)
    {
        var section = learningSections.First(section => section.Id == id);
        var column = Ui.Column(12, Ui.Muted("This applies to every session, whichever its type.", "caption-text"));
        ShowContent($"settings:{id}", DetailPage(section.Title, column), showContent: true);
        _ = FillSettingsAsync(column, id);
    }

    private async Task FillSettingsAsync(Gtk.Box column, string id)
    {
        var settingsView = new SettingsView(App, Navigator);
        column.Append(await settingsView.CreateLearningSectionAsync(id));
    }

    private Adw.NavigationPage DetailPage(string title, Gtk.Widget content)
    {
        var header = Adw.HeaderBar.New();
        header.SetTitleWidget(Adw.WindowTitle.New(title, ""));
        var toolbar = Adw.ToolbarView.New();
        toolbar.AddTopBar(header);
        toolbar.SetContent(Ui.Page(content, 680));

        return Adw.NavigationPage.New(toolbar, title);
    }

    private void ShowType(string id, bool showContent)
    {
        var name = profiles.Profiles.FirstOrDefault(profile => profile.Id == id)?.Name ?? "";
        var column = Ui.Column(18, Ui.Muted("Getting ready…"));
        var page = DetailPage(name, column);
        ShowContent($"type:{id}", page, showContent);
        _ = FillTypeAsync(column, id);
        page.OnShowing += (_, _) =>
        {
            if (column.GetFirstChild() is not null && editing?.Id == id)
            {
                FillOverview(column);
            }
        };
    }

    private SessionTypeEditing? editing;

    private async Task<SessionTypeEditing?> LoadEditingAsync(string id)
    {
        try
        {
            var detailJson = await App.Engine.SendAsync("profile.get", new { id });
            editing = new SessionTypeEditing(App, Navigator, detailJson, () =>
            {
                // My list, the mix and the exercises show on Learn: it builds itself again when shown.
            });

            return editing;
        }
        catch (Exception error)
        {
            await Navigator.ShowErrorAsync("The session type could not be opened", error);

            return null;
        }
    }

    private async Task FillTypeAsync(Gtk.Box column, string id)
    {
        if (await LoadEditingAsync(id) is not null)
        {
            FillOverview(column);
        }
    }

    /// <summary>A session type on one short page: whether Start Learning uses it, its name, length and difficulty, and a row each for what it asks.</summary>
    private void FillOverview(Gtk.Box column)
    {
        var shown = editing!;
        var id = shown.Id;
        Ui.RemoveAllChildren(column);

        var about = Adw.PreferencesGroup.New();
        about.SetDescription(Ui.Escape(shown.Text("description", "")));

        if (profiles.ActiveProfileId == id)
        {
            var used = Adw.ActionRow.New();
            used.SetTitle("Start Learning uses this type");
            var check = Gtk.Image.NewFromIconName("object-select-symbolic");
            check.AddCssClass("accent-text");
            used.AddPrefix(check);
            about.Add(used);
        }
        else
        {
            var use = Adw.ButtonRow.New();
            use.SetTitle("Use for Start Learning");
            use.OnActivated += async (_, _) =>
            {
                try
                {
                    await App.Engine.SendAsync("profile.activate", new { id });
                    profiles = await App.Engine.SendAsync<ProfilesState>("profiles");
                    FillLists();
                    FillOverview(column);
                }
                catch (Exception error)
                {
                    await Navigator.ShowErrorAsync("The session type could not be chosen", error);
                }
            };
            about.Add(use);
        }

        var nameRow = Adw.EntryRow.New();
        nameRow.SetTitle("Name");
        nameRow.SetText(shown.Text("name", ""));
        nameRow.SetShowApplyButton(true);
        nameRow.OnApply += async (_, _) =>
        {
            var name = nameRow.GetText().Trim();

            if (name.Length > 0)
            {
                await shown.SaveAsync(profile => profile["name"] = name, "The session type could not be renamed");
                profiles = await App.Engine.SendAsync<ProfilesState>("profiles");
                FillLists();
            }
        };
        about.Add(nameRow);
        column.Append(about);

        var length = Adw.PreferencesGroup.New();
        length.SetTitle("Length and Difficulty");
        length.Add(SpinRow("Questions", "", shown.Number("questionCount", 20), 5, 100, 5, value =>
            _ = shown.SaveAsync(profile => profile["questionCount"] = value, "The length could not be changed")));
        length.Add(ComboRow("Difficulty", shown.Choices("difficulty"), shown.Text("difficulty", "adaptive"), value =>
            _ = shown.SaveAsync(profile => profile["difficulty"] = value, "The difficulty could not be changed")));
        length.Add(SliderRow("Recall from Memory", "Low: mostly choosing from options. High: mostly answering with nothing to choose from.",
            shown.Number("recallShare", 50), 10, value => $"{value}%", value =>
                _ = shown.SaveAsync(profile => profile["recallShare"] = value, "Recall from memory could not be changed")));
        column.Append(length);

        var asks = Adw.PreferencesGroup.New();
        asks.SetTitle("What It Asks");
        asks.Add(LinkRow("Mix", shown.MixSummary(), () => _ = PushTypePageAsync(id, "mix")));
        var sourceLabel = shown.Choices("source").FirstOrDefault(choice => choice.Value == shown.Text("source", "new-and-known"))?.Label ?? "";
        asks.Add(LinkRow("Characters", sourceLabel, () => _ = PushTypePageAsync(id, "characters")));
        asks.Add(LinkRow("Exercises", ExercisesSummary(shown), () => _ = PushTypePageAsync(id, "exercises")));
        column.Append(asks);

        var copy = Ui.QuietButton("Make a Copy", () => _ = CopyAsync(id));
        var buttons = Ui.Row(8, copy);

        if (!shown.IsBuiltIn)
        {
            var delete = Ui.QuietButton("Delete…", () => _ = DeleteAsync(id, shown.Text("name", "")));
            delete.AddCssClass("destructive-action");
            buttons.Append(delete);
        }

        column.Append(buttons);
    }

    private string ExercisesSummary(SessionTypeEditing shown)
    {
        var available = exercises.Where(exercise => exercise.SuitsScript && exercise.CanBeHeard).ToList();
        var used = available.Count(exercise => shown.IsEnabled(exercise.Id));

        return $"{used} of {available.Count} on";
    }

    private async Task CopyAsync(string id)
    {
        try
        {
            var copied = await App.Engine.SendAsync("profile.copy", new { id });
            var copiedId = copied.GetProperty("profile").GetProperty("id").GetString()!;
            profiles = await App.Engine.SendAsync<ProfilesState>("profiles");
            ShowType(copiedId, showContent: true);
        }
        catch (Exception error)
        {
            await Navigator.ShowErrorAsync("The session type could not be copied", error);
        }
    }

    private async Task DeleteAsync(string id, string name)
    {
        var isConfirmed = await Navigator.ConfirmAsync($"Delete “{name}”?", "Start Learning then uses Smart session. Your progress is not affected.", "Delete", isDestructive: true);

        if (!isConfirmed)
        {
            return;
        }

        try
        {
            profiles = await App.Engine.SendAsync<ProfilesState>("profile.delete", new { id });
            ShowType(profiles.ActiveProfileId, showContent: true);
        }
        catch (Exception error)
        {
            await Navigator.ShowErrorAsync("The session type could not be deleted", error);
        }
    }

    private async Task PushTypePageAsync(string id, string kind)
    {
        if (editing?.Id != id && await LoadEditingAsync(id) is null)
        {
            return;
        }

        var shown = editing!;
        var column = Ui.Column(18);

        switch (kind)
        {
            case "mix":
                FillMix(column, shown);
                break;
            case "characters":
                FillCharacters(column, shown);
                break;
            default:
                FillExercises(column, shown);
                break;
        }

        var title = kind switch { "mix" => "Mix", "characters" => "Characters", _ => "Exercises" };
        detail?.Push(DetailPage(title, column));
    }

    /// <summary>How much of a session each kind of exercise takes.</summary>
    private static void FillMix(Gtk.Box column, SessionTypeEditing shown)
    {
        var group = Adw.PreferencesGroup.New();
        group.SetDescription("The shares are relative: the percentage beside each is how much of a session it takes. A kind at 0 is left out.");

        foreach (var category in shown.Categories)
        {
            var value = category.Value;
            group.Add(SliderRow(category.Label, category.Description, shown.Share(value), 5, share => shown.DescribeShare(value, share), share =>
                _ = shown.SaveAsync(profile => SessionTypeEditing.SetEntry(profile, "categoryShares", value, share), "The mix could not be changed")));
        }

        column.Append(group);

        var lean = Adw.PreferencesGroup.New();
        lean.Add(SwitchRow("Lean toward Weak Skills", "Moves the mix toward what you forget", shown.Flag("adaptsToWeakSkills"), isOn =>
            _ = shown.SaveAsync(profile => profile["adaptsToWeakSkills"] = isOn, "The mix could not be changed")));
        column.Append(lean);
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

    private static Adw.ActionRow LinkRow(string title, string detail, Action open)
    {
        var row = Adw.ActionRow.New();
        row.SetTitle(Ui.Escape(title));
        row.SetSubtitle(Ui.Escape(detail));
        row.SetActivatable(true);
        row.AddSuffix(Gtk.Image.NewFromIconName(Ui.Icons.Next));
        row.OnActivated += (_, _) => open();

        return row;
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

    /// <summary>A slider from 0 to 100 that saves once it rests, with its value beside the title.</summary>
    private static Adw.PreferencesRow SliderRow(string title, string detail, int value, int step, Func<int, string> format, Action<int> commit)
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

        var scale = Gtk.Scale.NewWithRange(Gtk.Orientation.Horizontal, 0, 100, step);
        scale.SetValue(value);
        scale.SetDrawValue(false);
        scale.SetTooltipText(title);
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

/// <summary>A labelled engine choice: a category of exercises with what it trains, a skill, a difficulty…</summary>
public sealed record NamedChoice(string Value, string Label, string Description = "");

/// <summary>
/// One session type as the pages edit it, kept as the JSON the engine sent so that fields a newer engine
/// adds survive an edit here. Every change is saved at once; the engine refuses anything a session
/// could not follow, and the pages then show what is really saved.
/// </summary>
public sealed class SessionTypeEditing
{
    private readonly AppState app;
    private readonly INavigator navigator;
    private readonly Action saved;
    private readonly JsonElement choices;
    private JsonObject profile;

    public SessionTypeEditing(AppState app, INavigator navigator, JsonElement detail, Action saved)
    {
        this.app = app;
        this.navigator = navigator;
        this.saved = saved;
        profile = JsonNode.Parse(detail.GetProperty("profile").GetRawText())!.AsObject();
        IsBuiltIn = detail.TryGetProperty("isBuiltIn", out var builtIn) && builtIn.GetBoolean();
        Categories = Read(detail.GetProperty("categories"));
        Skills = Read(detail.GetProperty("skills"));
        choices = detail.GetProperty("choices").Clone();
    }

    public bool IsBuiltIn { get; }
    public IReadOnlyList<NamedChoice> Categories { get; }
    public IReadOnlyList<NamedChoice> Skills { get; }
    public string Id => Text("id", "");

    private static List<NamedChoice> Read(JsonElement list) =>
        list.Deserialize<List<NamedChoice>>(AkaruiJson.Options) ?? [];

    public IReadOnlyList<NamedChoice> Choices(string name) =>
        choices.TryGetProperty(name, out var list) ? Read(list) : [];

    public string Text(string key, string fallback) => profile[key] is JsonValue value && value.TryGetValue<string>(out var text) ? text : fallback;

    public int Number(string key, int fallback) => profile[key] is JsonValue value && value.TryGetValue<double>(out var number) ? (int)number : fallback;

    public bool Flag(string key) => profile[key] is JsonValue value && value.TryGetValue<bool>(out var flag) && flag;

    public IReadOnlyList<string> Texts(string key) =>
        profile[key] is JsonArray array ? array.Select(item => item?.GetValue<string>() ?? "").Where(item => item.Length > 0).ToList() : [];

    private JsonNode? Entry(string objectKey, string key) => profile[objectKey] is JsonObject entries ? entries[key] : null;

    public int Share(string category) => Entry("categoryShares", category) is JsonValue value && value.TryGetValue<double>(out var share) ? (int)share : 0;

    public int TotalShare => profile["categoryShares"] is JsonObject shares
        ? shares.Sum(entry => entry.Value is JsonValue value && value.TryGetValue<double>(out var share) ? (int)share : 0)
        : 0;

    public bool IsEnabled(string exerciseId) => !Texts("disabledExerciseIds").Contains(exerciseId);

    public string Frequency(string exerciseId) => Entry("exerciseFrequencies", exerciseId) is JsonValue value && value.TryGetValue<string>(out var frequency) ? frequency : "normal";

    public int ExactCount(string exerciseId) => Entry("exactQuestionCounts", exerciseId) is JsonValue value && value.TryGetValue<double>(out var count) ? (int)count : 0;

    /// <summary>The largest shares, as a mix is read at a glance: "Writing 40% · Reading 30% · …".</summary>
    public string MixSummary()
    {
        var total = Math.Max(1, TotalShare);
        var largest = Categories.Select(category => (category.Label, Share: Share(category.Value)))
            .Where(entry => entry.Share > 0)
            .OrderByDescending(entry => entry.Share)
            .ToList();
        var shown = largest.Take(2).Select(entry => $"{entry.Label} {Math.Round(entry.Share * 100.0 / total, MidpointRounding.AwayFromZero)}%").ToList();

        if (largest.Count > 2)
        {
            shown.Add("…");
        }

        return string.Join(" · ", shown);
    }

    /// <summary>How much of a session a category takes, if its share were this.</summary>
    public string DescribeShare(string category, int share)
    {
        var total = TotalShare - Share(category) + share;

        return total > 0 ? $"{Math.Round(share * 100.0 / total, MidpointRounding.AwayFromZero)}%" : "0%";
    }

    public static void SetEntry(JsonObject profile, string objectKey, string key, JsonNode? value)
    {
        if (profile[objectKey] is not JsonObject entries)
        {
            entries = [];
            profile[objectKey] = entries;
        }

        entries[key] = value;
    }

    public static void SetEnabled(JsonObject profile, string exerciseId, bool isEnabled)
    {
        var disabled = profile["disabledExerciseIds"] is JsonArray array
            ? array.Select(item => item?.GetValue<string>() ?? "").Where(item => item.Length > 0 && item != exerciseId).ToList()
            : [];

        if (!isEnabled)
        {
            disabled.Add(exerciseId);
        }

        profile["disabledExerciseIds"] = new JsonArray(disabled.Select(item => JsonValue.Create(item)).ToArray<JsonNode?>());
    }

    public async Task SaveAsync(Action<JsonObject> change, string failure)
    {
        var changed = profile.DeepClone().AsObject();
        change(changed);

        try
        {
            var answer = await app.Engine.SendAsync("profile.save", new { profile = changed });
            profile = JsonNode.Parse(answer.GetProperty("profile").GetRawText())!.AsObject();
            saved();
        }
        catch (Exception error)
        {
            await navigator.ShowErrorAsync(failure, error);
        }
    }
}
