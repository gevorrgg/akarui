using System.Text.Json.Nodes;
using Akarui.Shared;
using Akarui.Shared.Protocol;
using Akarui.Windows.Controls;
using Akarui.Windows.Services;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace Akarui.Windows.Views;

/// <summary>
/// What sessions ask and how, as on the Mac: the session types and the settings of every session, in
/// one list in two groups that say what they apply to. A session type is a short page; its mix, its
/// characters and its exercises each open a page of their own. The chosen item shows beside the list
/// where the window is wide, and over it where it is narrow.
/// </summary>
public sealed class ExercisesView(AppState app, INavigator navigator) : AppView(app, navigator)
{
    private const double NarrowWidth = 720;

    private readonly Grid layout = new();
    private readonly Grid listPane = new();
    private readonly Grid detailPane = new();
    private readonly StackPanel typesHost = Ui.Column(0);
    private readonly StackPanel sessionHost = Ui.Column(0);
    private readonly StackPanel listGroups = Ui.Column(18);
    private readonly StackPanel searchResults = Ui.Column(18);
    private readonly TextBox searchBox = new() { PlaceholderText = "Search exercises and settings" };
    private ProfilesState profiles = null!;
    private IReadOnlyList<ExerciseInfo> exercises = [];
    private IReadOnlyList<SettingsSection> learningSections = [];
    private string chosen = "";
    private PageStack? detail;
    private SessionTypeEditing? editing;
    private bool isNarrow;
    private bool showsDetailWhenNarrow;

    public override async Task LoadAsync()
    {
        await ReloadStateAsync();

        layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(320) });
        layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        listPane.Children.Add(CreateListPage());
        Grid.SetColumn(detailPane, 1);
        layout.Children.Add(listPane);
        layout.Children.Add(detailPane);
        layout.SizeChanged += (_, args) => UseWidth(args.NewSize.Width);

        ShowType(profiles.ActiveProfileId, showContent: false);
        Content = layout;
    }

    public override void HandleKey(KeyRoutedEventArgs args)
    {
        if (detail?.HandleKey(args) == true)
        {
            return;
        }

        // Narrow: Back from a detail returns to the list.
        if (isNarrow && showsDetailWhenNarrow && args.Key is global::Windows.System.VirtualKey.Escape or global::Windows.System.VirtualKey.GoBack)
        {
            showsDetailWhenNarrow = false;
            ApplyLayout();
            args.Handled = true;
        }
    }

    private async Task ReloadStateAsync()
    {
        profiles = await App.Engine.SendAsync<ProfilesState>("profiles");
        exercises = await App.Engine.SendAsync<List<ExerciseInfo>>("exercises");
        var settings = await App.Engine.SendAsync<SettingsState>("settings");
        learningSections = settings.Sections.Where(section => section.IsForLearning).ToList();
    }

    // Wide and narrow

    private void UseWidth(double width)
    {
        var wasNarrow = isNarrow;
        isNarrow = width < NarrowWidth;

        if (wasNarrow != isNarrow)
        {
            ApplyLayout();
        }
    }

    private void ApplyLayout()
    {
        if (!isNarrow)
        {
            layout.ColumnDefinitions[0].Width = new GridLength(320);
            layout.ColumnDefinitions[1].Width = new GridLength(1, GridUnitType.Star);
            listPane.Visibility = Visibility.Visible;
            detailPane.Visibility = Visibility.Visible;
            Grid.SetColumn(detailPane, 1);

            return;
        }

        // One pane at a time, the full width.
        layout.ColumnDefinitions[0].Width = new GridLength(1, GridUnitType.Star);
        layout.ColumnDefinitions[1].Width = new GridLength(0);
        Grid.SetColumn(detailPane, 0);
        listPane.Visibility = showsDetailWhenNarrow ? Visibility.Collapsed : Visibility.Visible;
        detailPane.Visibility = showsDetailWhenNarrow ? Visibility.Visible : Visibility.Collapsed;
    }

    // The list

    private UIElement CreateListPage()
    {
        AutomationProperties.SetName(searchBox, "Search Exercises and Settings");
        searchBox.TextChanged += (_, _) => ShowSearch(searchBox.Text.Trim());

        FillLists();

        var typesTitle = Ui.Heading("Session Types", Theme, Ui.BodySize);
        var typesNote = Ui.Muted("Start Learning uses the checked one. Each keeps its own length, mix and exercises.", Theme, Ui.CaptionSize);
        var sessionTitle = Ui.Heading("Every Session", Theme, Ui.BodySize);
        var sessionNote = Ui.Muted("These apply to every session, whichever its type.", Theme, Ui.CaptionSize);

        listGroups.Children.Add(Ui.Column(8, typesTitle, typesHost, typesNote));
        listGroups.Children.Add(Ui.Column(8, sessionTitle, sessionHost, sessionNote));
        searchResults.Visibility = Visibility.Collapsed;

        var title = Ui.Heading("Exercises", Theme, Ui.BodyLargeSize);
        var column = Ui.Column(18, title, searchBox, listGroups, searchResults);
        column.Padding = new Thickness(16, 16, 16, 32);

        return new ScrollViewer { Content = column, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    }

    private void FillLists()
    {
        typesHost.Children.Clear();
        sessionHost.Children.Clear();

        var typeRows = profiles.Profiles.Select(profile =>
        {
            var id = profile.Id;

            return (UIElement)ListEntry(profile.Name, profile.Description, isChecked: id == profiles.ActiveProfileId, isChosen: chosen == $"type:{id}", () => ShowType(id, showContent: true));
        });
        typesHost.Children.Add(ListGroup.Box(typeRows, Theme));

        var sessionRows = learningSections.Select(section =>
        {
            var id = section.Id;

            return (UIElement)ListEntry(section.Title, "", isChecked: false, isChosen: chosen == $"settings:{id}", () => ShowSettings(id));
        });
        sessionHost.Children.Add(ListGroup.Box(sessionRows, Theme));
    }

    private Button ListEntry(string title, string detailText, bool isChecked, bool isChosen, Action open)
    {
        var suffixes = new List<UIElement>();

        if (isChecked)
        {
            var check = Ui.Icon(Glyphs.Check, 14);
            check.Foreground = new SolidColorBrush(Theme.Accent);
            ToolTipService.SetToolTip(check, "Used by Start Learning");
            suffixes.Add(check);
        }

        var row = ListRow.Create(Theme, title, detailText, null, suffixes, open);

        if (isChosen && !isNarrow)
        {
            row.Background = new SolidColorBrush(Theme.AccentSoft);
        }

        return row;
    }

    private void ShowSearch(string query)
    {
        searchResults.Children.Clear();
        var isSearching = query.Length > 0;
        listGroups.Visibility = isSearching ? Visibility.Collapsed : Visibility.Visible;
        searchResults.Visibility = isSearching ? Visibility.Visible : Visibility.Collapsed;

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
            var rows = foundExercises.Select(exercise => (UIElement)ListEntry(exercise.Name, exercise.CategoryName, false, false, () =>
            {
                ShowType(activeId, showContent: true);
                _ = PushTypePageAsync(activeId, "exercises");
            }));
            searchResults.Children.Add(ListGroup.Create($"Exercises in {activeName}", rows, Theme));
        }

        if (foundSettings.Count > 0)
        {
            var rows = foundSettings.Select(found => (UIElement)ListEntry(found.setting.Title, found.section.Title, false, false, () => ShowSettings(found.section.Id)));
            searchResults.Children.Add(ListGroup.Create("Every Session", rows, Theme));
        }

        if (foundExercises.Count == 0 && foundSettings.Count == 0)
        {
            searchResults.Children.Add(Ui.Centered(Ui.Muted($"Nothing found for “{query}”.", Theme)));
        }
    }

    // The detail

    private void ShowContent(string place, string title, UIElement content, bool showContent)
    {
        chosen = place;
        FillLists();
        detail = new PageStack(Theme);
        // Narrow, the first detail page goes back to the list.
        var page = detail.CreatePage(title, content, showsBack: isNarrow);
        detail.SetRoot(page);

        if (isNarrow && page is Grid pageGrid)
        {
            HookNarrowBack(pageGrid);
        }

        detailPane.Children.Clear();
        detailPane.Children.Add(detail.Host);

        if (showContent)
        {
            showsDetailWhenNarrow = true;
            ApplyLayout();
        }
    }

    /// <summary>On a narrow window, the back button of the first detail page returns to the list.</summary>
    private void HookNarrowBack(Grid page)
    {
        if (page.Children.FirstOrDefault() is Grid header && header.Children.FirstOrDefault() is Button back)
        {
            back.Click += (_, _) =>
            {
                showsDetailWhenNarrow = false;
                ApplyLayout();
            };
        }
    }

    private static ScrollViewer DetailScroller(UIElement content) => CreateScrollingPage(content, 680);

    private void ShowSettings(string id)
    {
        var section = learningSections.First(section => section.Id == id);
        var column = Ui.Column(12, Ui.Muted("This applies to every session, whichever its type.", Theme, Ui.CaptionSize));
        ShowContent($"settings:{id}", section.Title, DetailScroller(column), showContent: true);
        _ = FillSettingsAsync(column, id);
    }

    private async Task FillSettingsAsync(StackPanel column, string id)
    {
        var settingsView = new SettingsView(App, Navigator);

        try
        {
            column.Children.Add(await settingsView.CreateLearningSectionAsync(id));
        }
        catch (EngineException error)
        {
            await Navigator.ShowErrorAsync("The settings could not be loaded", error);
        }
    }

    private void ShowType(string id, bool showContent)
    {
        var name = profiles.Profiles.FirstOrDefault(profile => profile.Id == id)?.Name ?? "";
        var column = Ui.Column(18, Ui.Muted("Getting ready…", Theme));
        ShowContent($"type:{id}", name, DetailScroller(column), showContent);
        _ = FillTypeAsync(column, id);
        detail!.Popped += () =>
        {
            if (editing?.Id == id)
            {
                FillOverview(column);
            }
        };
    }

    private async Task<SessionTypeEditing?> LoadEditingAsync(string id)
    {
        try
        {
            var detailJson = await App.Engine.SendAsync("profile.get", new { id });
            // My list, the mix and the exercises show on Learn: it builds itself again when shown.
            editing = new SessionTypeEditing(App.Engine, detailJson, saved: () => { }, failed: Navigator.ShowErrorAsync);

            return editing;
        }
        catch (Exception error)
        {
            await Navigator.ShowErrorAsync("The session type could not be opened", error);

            return null;
        }
    }

    private async Task FillTypeAsync(StackPanel column, string id)
    {
        if (await LoadEditingAsync(id) is not null)
        {
            FillOverview(column);
        }
    }

    /// <summary>A session type on one short page: whether Start Learning uses it, its name, length and difficulty, and a row each for what it asks.</summary>
    private void FillOverview(StackPanel column)
    {
        var shown = editing!;
        var id = shown.Id;
        column.Children.Clear();

        var description = shown.Text("description", "");

        if (description.Length > 0)
        {
            column.Children.Add(Ui.Muted(description, Theme));
        }

        var about = new List<UIElement>();

        if (profiles.ActiveProfileId == id)
        {
            var check = Ui.Icon(Glyphs.Check, 14);
            check.Foreground = new SolidColorBrush(Theme.Accent);
            about.Add(SettingRow("Start Learning uses this type", "", check));
        }
        else
        {
            var use = Ui.QuietButton("Use for Start Learning", async (_, _) =>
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
            });
            about.Add(SettingRow("Start Learning", "Uses another type now", use));
        }

        var nameBox = new TextBox { Text = shown.Text("name", ""), MinWidth = 200 };
        AutomationProperties.SetName(nameBox, "Name");
        var rename = Ui.QuietButton("Rename", async (_, _) =>
        {
            var name = nameBox.Text.Trim();

            if (name.Length > 0)
            {
                await shown.SaveAsync(profile => profile["name"] = name, "The session type could not be renamed");
                profiles = await App.Engine.SendAsync<ProfilesState>("profiles");
                FillLists();
            }
        });
        about.Add(SettingRow("Name", "", Ui.Row(8, nameBox, rename)));
        column.Children.Add(ListGroup.Box(about, Theme));

        column.Children.Add(ListGroup.Create("Length and Difficulty",
        [
            NumberRow("Questions", "", shown.Number("questionCount", 20), 5, 100, 5, value =>
                _ = shown.SaveAsync(profile => profile["questionCount"] = value, "The length could not be changed")),
            ChoiceRow("Difficulty", shown.Choices("difficulty"), shown.Text("difficulty", "adaptive"), value =>
                _ = shown.SaveAsync(profile => profile["difficulty"] = value, "The difficulty could not be changed")),
            SliderRow("Recall from Memory", "Low: mostly choosing from options. High: mostly answering with nothing to choose from.",
                shown.Number("recallShare", 50), 10, value => $"{value}%", value =>
                    _ = shown.SaveAsync(profile => profile["recallShare"] = value, "Recall from memory could not be changed")),
        ], Theme));

        var sourceLabel = shown.Choices("source").FirstOrDefault(choice => choice.Value == shown.Text("source", "new-and-known"))?.Label ?? "";
        column.Children.Add(ListGroup.Create("What It Asks",
        [
            ListRow.Create(Theme, "Mix", shown.MixSummary(), null, [], () => _ = PushTypePageAsync(id, "mix")),
            ListRow.Create(Theme, "Characters", sourceLabel, null, [], () => _ = PushTypePageAsync(id, "characters")),
            ListRow.Create(Theme, "Exercises", ExercisesSummary(shown), null, [], () => _ = PushTypePageAsync(id, "exercises")),
        ], Theme));

        var buttons = Ui.Row(8, Ui.QuietButton("Make a Copy", (_, _) => _ = CopyAsync(id)));

        if (!shown.IsBuiltIn)
        {
            var delete = Ui.QuietButton("Delete…", (_, _) => _ = DeleteAsync(id, shown.Text("name", "")));
            delete.Foreground = new SolidColorBrush(Theme.Missed);
            buttons.Children.Add(delete);
        }

        column.Children.Add(buttons);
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

        if (detail is not null)
        {
            detail.Push(detail.CreatePage(title, DetailScroller(column)));
        }
    }

    /// <summary>How much of a session each kind of exercise takes.</summary>
    private void FillMix(StackPanel column, SessionTypeEditing shown)
    {
        column.Children.Add(Ui.Muted("The shares are relative: the percentage beside each is how much of a session it takes. A kind at 0 is left out.", Theme, Ui.CaptionSize));

        var rows = shown.Categories.Select(category =>
        {
            var value = category.Value;

            return (UIElement)SliderRow(category.Label, category.Description, shown.Share(value), 5, share => shown.DescribeShare(value, share), share =>
                _ = shown.SaveAsync(profile => SessionTypeEditing.SetEntry(profile, "categoryShares", value, share), "The mix could not be changed"));
        });
        column.Children.Add(ListGroup.Box(rows, Theme));

        column.Children.Add(ListGroup.Box(
        [
            SwitchRow("Lean toward Weak Skills", "Moves the mix toward what you forget", shown.Flag("adaptsToWeakSkills"), isOn =>
                _ = shown.SaveAsync(profile => profile["adaptsToWeakSkills"] = isOn, "The mix could not be changed")),
        ], Theme));
    }

    /// <summary>Which characters a session takes, in which order, and what is practised about them.</summary>
    private void FillCharacters(StackPanel column, SessionTypeEditing shown)
    {
        var source = shown.Text("source", "new-and-known");
        var customBox = new TextBox { Text = shown.Text("customSymbols", ""), MinWidth = 220, FontFamily = Theme.CharacterFont, Language = "ja" };
        AutomationProperties.SetName(customBox, "Kanji");
        var applyCustom = Ui.QuietButton("Save", (_, _) => _ = shown.SaveAsync(profile => profile["customSymbols"] = customBox.Text, "Your list of kanji could not be changed"));
        var customRow = SettingRow("Kanji", "", Ui.Row(8, customBox, applyCustom));
        customRow.Visibility = source == "custom" ? Visibility.Visible : Visibility.Collapsed;

        column.Children.Add(ListGroup.Box(
        [
            ChoiceRow("Take Them From", shown.Choices("source"), source, value =>
            {
                customRow.Visibility = value == "custom" ? Visibility.Visible : Visibility.Collapsed;
                _ = shown.SaveAsync(profile => profile["source"] = value, "Where characters come from could not be changed");
            }),
            customRow,
            ChoiceRow("Order of New Ones", shown.Choices("order"), shown.Text("order", "recommended"), value =>
                _ = shown.SaveAsync(profile => profile["order"] = value, "The order could not be changed")),
            NumberRow("Most Strokes", "0 means no limit", shown.Number("maximumStrokes", 0), 0, 24, 1, value =>
                _ = shown.SaveAsync(profile => profile["maximumStrokes"] = value, "The most strokes could not be changed")),
            SwitchRow("Skip Mastered Ones", "", shown.Flag("skipsMastered"), isOn =>
                _ = shown.SaveAsync(profile => profile["skipsMastered"] = isOn, "Which characters come could not be changed")),
        ], Theme));

        var chips = new WrapPanel { Spacing = 8 };
        var buttons = new List<(string Value, ToggleButton Button)>();
        var isUpdating = false;

        void ShowSkills()
        {
            isUpdating = true;
            var enabled = shown.Texts("enabledSkills");

            foreach (var (value, button) in buttons)
            {
                button.IsChecked = enabled.Contains(value);
                // At least one skill stays on.
                button.IsEnabled = !(enabled.Count == 1 && enabled.Contains(value));
            }

            isUpdating = false;
        }

        foreach (var skill in shown.Skills)
        {
            var button = new ToggleButton { Content = skill.Label, CornerRadius = new CornerRadius(16), Padding = new Thickness(14, 5, 14, 6) };
            ToolTipService.SetToolTip(button, skill.Description);
            var value = skill.Value;
            button.Click += async (_, _) =>
            {
                if (isUpdating)
                {
                    return;
                }

                var chosenSkills = buttons.Where(entry => entry.Button.IsChecked == true).Select(entry => entry.Value).ToList();
                await shown.SaveAsync(profile => profile["enabledSkills"] = new JsonArray(chosenSkills.Select(skill => JsonValue.Create(skill)).ToArray<JsonNode?>()), "The skills could not be changed");
                ShowSkills();
            };
            buttons.Add((value, button));
            chips.Children.Add(button);
        }

        ShowSkills();
        column.Children.Add(Ui.Column(8,
            Ui.Heading("Skills", Theme, Ui.BodySize),
            Ui.Muted("What is practised about each character. At least one stays on.", Theme, Ui.CaptionSize),
            chips));
    }

    /// <summary>Every exercise of the session type, by kind: one line each, its options behind a button beside it.</summary>
    private void FillExercises(StackPanel column, SessionTypeEditing shown)
    {
        foreach (var category in shown.Categories)
        {
            var inCategory = exercises.Where(exercise => exercise.Category == category.Value && exercise.SuitsScript).ToList();

            if (inCategory.Count == 0)
            {
                continue;
            }

            var group = ListGroup.Create(category.Label, inCategory.Select(exercise => (UIElement)ExerciseRow(exercise, shown)), Theme);

            if (shown.Share(category.Value) == 0)
            {
                group.Children.Insert(1, Ui.Muted($"{category.Label} is at 0 in the mix, so these are not asked.", Theme, Ui.CaptionSize));
            }

            column.Children.Add(group);
        }
    }

    /// <summary>One exercise: on or off, and, behind a button, how often and how many times at least.</summary>
    private Grid ExerciseRow(ExerciseInfo exercise, SessionTypeEditing shown)
    {
        var detailText = Ui.Muted("", Theme, Ui.CaptionSize);
        var toggle = new ToggleSwitch { OnContent = "", OffContent = "", MinWidth = 0, IsEnabled = exercise.CanBeHeard };
        AutomationProperties.SetName(toggle, exercise.Name);
        Button? options = null;

        void Show()
        {
            var isOn = shown.IsEnabled(exercise.Id) && exercise.CanBeHeard;
            toggle.IsOn = isOn;
            options!.Visibility = isOn ? Visibility.Visible : Visibility.Collapsed;
            detailText.Text = ExerciseDetail(exercise, shown, isOn);
            detailText.Visibility = detailText.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        options = Ui.IconButton(Glyphs.Options, $"Options: {exercise.Name}", (_, _) => _ = ShowExerciseOptionsAsync(exercise, shown, Show), 32);
        Show();

        toggle.Toggled += async (_, _) =>
        {
            var turnsOn = toggle.IsOn;

            if (turnsOn != (shown.IsEnabled(exercise.Id) && exercise.CanBeHeard))
            {
                await shown.SaveAsync(profile => SessionTypeEditing.SetEnabled(profile, exercise.Id, turnsOn), $"“{exercise.Name}” could not be changed");
                Show();
            }
        };

        var controls = Ui.Row(4, options, toggle);

        return SettingRow(exercise.Name, detailText, controls);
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

    private async Task ShowExerciseOptionsAsync(ExerciseInfo exercise, SessionTypeEditing shown, Action refresh)
    {
        var content = Ui.Column(12,
            Ui.Muted("Every session asks it at least that many times, whatever the mix.", Theme, Ui.CaptionSize),
            ListGroup.Box(
            [
                ChoiceRow("How Often", shown.Choices("frequency"), shown.Frequency(exercise.Id), value =>
                    _ = shown.SaveAsync(profile => SessionTypeEditing.SetEntry(profile, "exerciseFrequencies", exercise.Id, value), $"How often “{exercise.Name}” comes could not be changed")),
                NumberRow("Always Include", "0 means no minimum", shown.ExactCount(exercise.Id), 0, 50, 1, value =>
                    _ = shown.SaveAsync(profile => SessionTypeEditing.SetEntry(profile, "exactQuestionCounts", exercise.Id, value), $"How often “{exercise.Name}” comes could not be changed")),
            ], Theme));

        var dialog = new ContentDialog
        {
            Title = exercise.Name,
            Content = content,
            CloseButtonText = "Done",
            XamlRoot = Navigator.XamlRoot,
            RequestedTheme = Theme.ElementTheme,
        };

        await dialog.ShowAsync();
        refresh();
    }

    // Rows

    /// <summary>The title and description on the left, the control on the right, as in Settings.</summary>
    private Grid SettingRow(string title, object description, UIElement control)
    {
        var row = new Grid { ColumnSpacing = 16, MinHeight = Theme.RowHeight, Padding = new Thickness(16, 10, 12, 10) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var label = Ui.Column(2, Ui.Text(title, Theme));

        switch (description)
        {
            case string text when text.Length > 0:
                label.Children.Add(Ui.Muted(text, Theme, Ui.CaptionSize));
                break;
            case UIElement element:
                label.Children.Add(element);
                break;
        }

        label.VerticalAlignment = VerticalAlignment.Center;
        row.Children.Add(label);

        if (control is FrameworkElement element2)
        {
            element2.VerticalAlignment = VerticalAlignment.Center;
            AutomationProperties.SetName(element2, AutomationProperties.GetName(element2) is { Length: > 0 } name ? name : title);
        }

        Grid.SetColumn((FrameworkElement)control, 1);
        row.Children.Add(control);

        return row;
    }

    private Grid SwitchRow(string title, string description, bool isOn, Action<bool> change)
    {
        var toggle = new ToggleSwitch { IsOn = isOn, OnContent = "", OffContent = "", MinWidth = 0 };
        toggle.Toggled += (_, _) => change(toggle.IsOn);

        return SettingRow(title, description, toggle);
    }

    /// <summary>A number with − and + that saves once it rests, not at every step of a held button.</summary>
    private Grid NumberRow(string title, string description, int value, int minimum, int maximum, int step, Action<int> change)
    {
        var box = new NumberBox
        {
            Value = value,
            Minimum = minimum,
            Maximum = maximum,
            SmallChange = step,
            LargeChange = step * 2,
            SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Inline,
            MinWidth = 130,
        };

        var saved = value;
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();

            if (double.IsNaN(box.Value))
            {
                box.Value = saved;

                return;
            }

            var current = (int)Math.Clamp(Math.Round(box.Value), minimum, maximum);

            if (current != saved)
            {
                saved = current;
                change(current);
            }
        };
        box.ValueChanged += (_, _) =>
        {
            timer.Stop();
            timer.Start();
        };

        return SettingRow(title, description, box);
    }

    private Grid ChoiceRow(string title, IReadOnlyList<NamedChoice> choices, string value, Action<string> change)
    {
        var box = new ComboBox { MinWidth = 180 };

        foreach (var choice in choices)
        {
            box.Items.Add(new ComboBoxItem { Content = choice.Label, Tag = choice.Value });
        }

        var chosenIndex = choices.ToList().FindIndex(choice => choice.Value == value);
        box.SelectedIndex = Math.Max(0, chosenIndex);
        var description = Ui.Muted(chosenIndex >= 0 ? choices[chosenIndex].Description : "", Theme, Ui.CaptionSize);
        description.Visibility = description.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;

        box.SelectionChanged += (_, _) =>
        {
            var index = box.SelectedIndex;

            if (index >= 0 && index < choices.Count && choices[index].Value != value)
            {
                value = choices[index].Value;
                description.Text = choices[index].Description;
                description.Visibility = description.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
                change(value);
            }
        };

        return SettingRow(title, description, box);
    }

    /// <summary>A slider from 0 to 100 that saves once it rests, with its value beside the title.</summary>
    private StackPanel SliderRow(string title, string description, int value, int step, Func<int, string> format, Action<int> commit)
    {
        var valueText = Ui.Text(format(value), Theme);
        valueText.FontWeight = FontWeights.SemiBold;
        var titleText = Ui.Text(title, Theme);
        var heading = new Grid();
        heading.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        heading.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        heading.Children.Add(titleText);
        Grid.SetColumn(valueText, 1);
        heading.Children.Add(valueText);

        var column = Ui.Column(2, heading);

        if (description.Length > 0)
        {
            column.Children.Add(Ui.Muted(description, Theme, Ui.CaptionSize));
        }

        var slider = new Slider { Minimum = 0, Maximum = 100, StepFrequency = step, SnapsTo = SliderSnapsTo.StepValues, Value = value };
        AutomationProperties.SetName(slider, title);
        column.Children.Add(slider);
        column.Padding = new Thickness(16, 10, 16, 6);

        var saved = value;
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(450) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            var current = (int)(Math.Round(slider.Value / step) * step);

            if (current != saved)
            {
                saved = current;
                commit(current);
            }
        };
        slider.ValueChanged += (_, _) =>
        {
            var current = (int)(Math.Round(slider.Value / step) * step);
            valueText.Text = format(current);
            timer.Stop();
            timer.Start();
        };

        return column;
    }
}
