using System.Text.Json;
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
/// Exercises as on the Mac: one column that lists what can be started (the session types, the JLPT
/// levels, liked exercises, then the library of exercises by kind); every row starts its session at
/// once. The gear opens Exercise Settings as a page of its own, and Back returns here.
/// </summary>
public sealed class ExercisesView(AppState app, INavigator navigator) : AppView(app, navigator)
{
    private const double PageWidth = 680;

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

    private static readonly Dictionary<int, string> LevelColors = new() { [5] = "#2FB452", [4] = "#1FA8B0", [3] = "#1F74F0", [2] = "#5856D6", [1] = "#9A4FD8" };

    private readonly StackPanel homeColumn = Ui.Column(24);
    private PageStack stack = null!;
    private ProfilesState profiles = null!;
    private List<ExerciseInfo> exercises = [];
    private IReadOnlyList<SettingsSection> learningSections = [];
    private IReadOnlyList<NamedChoice> categories = [];
    private bool homeIsStale;

    public override async Task LoadAsync()
    {
        await ReloadStateAsync();
        stack = new PageStack(Theme);
        FillHome();
        var settingsButton = Ui.IconButton(Glyphs.Options, "Exercise Settings", (_, _) => stack.Push(CreateSettingsPage()), 36);
        stack.SetRoot(stack.CreatePage("Exercises", CreateScrollingPage(homeColumn, PageWidth), [settingsButton], showsBack: false));
        // Back on the list: likes, the session type in use and its kinds may have changed meanwhile.
        stack.Popped += () =>
        {
            if (!stack.CanGoBack)
            {
                _ = RefreshHomeAsync();
            }
        };
        Content = stack.Host;
    }

    public override void HandleKey(KeyRoutedEventArgs args) => stack.HandleKey(args);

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
        catch (Exception error) when (error is EngineException or JsonException)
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

    private void FillHome()
    {
        homeColumn.Children.Clear();

        var sessions = profiles.Profiles.Select(profile =>
        {
            var badge = profile.Id == profiles.ActiveProfileId ? "Start Learning" : null;
            var focus = new SessionFocus(ProfileId: profile.Id);

            return (UIElement)LaunchRow(SessionTypeIcon(profile.Id), profile.Name, profile.Description, badge, () => Navigator.StartSession(focus: focus));
        });
        homeColumn.Children.Add(Section("Sessions", sessions, $"Start Learning uses {ActiveName}. Change it in Exercise Settings."));

        var levels = new[] { 5, 4, 3, 2, 1 }.Select(level =>
        {
            var focus = new SessionFocus(Level: level);

            return (UIElement)LaunchRow(TextIcon(level.ToString(System.Globalization.CultureInfo.InvariantCulture), LevelColors[level]), $"JLPT N{level}", LevelDetails[level], null, () => Navigator.StartSession(focus: focus));
        });
        homeColumn.Children.Add(Section("JLPT", levels, $"Only the kanji of that level, new and known, in the mix of {ActiveName}."));

        var favorites = Available.Where(exercise => exercise.Preference == "like").ToList();

        if (favorites.Count > 0)
        {
            homeColumn.Children.Add(Section("Favorites", favorites.Select(exercise => (UIElement)ExerciseLaunchRow(exercise)), "Liked exercises come up more often in mixed sessions."));
        }

        var library = new List<UIElement>();

        foreach (var category in categories)
        {
            var inCategory = ExercisesIn(category.Value);

            if (inCategory.Count == 0)
            {
                continue;
            }

            var count = ListRow.Detail(inCategory.Count.ToString(System.Globalization.CultureInfo.CurrentCulture), Theme);
            var shown = category;
            library.Add(ListRow.Create(Theme, category.Label, category.Description, CategoryIcon(category.Value), [count], () => stack.Push(CreateCategoryPage(shown))));
        }

        homeColumn.Children.Add(Section("Library", library, null));
    }

    /// <summary>One kind of exercise: a row that starts a session of all of them, then each exercise, liked ones first.</summary>
    private FrameworkElement CreateCategoryPage(NamedChoice category)
    {
        var focus = new SessionFocus(Category: category.Value);
        var practice = ListGroup.Box([LaunchRow(CategoryIcon(category.Value), $"Practice {category.Label}", category.Description, null, () => Navigator.StartSession(focus: focus))], Theme);
        var list = Section("Exercises", ExercisesIn(category.Value).Select(exercise => (UIElement)ExerciseLaunchRow(exercise)),
            "Click an exercise to practise only it. A heart brings it up more often in mixed sessions, a thumbs-down less often.");

        return stack.CreatePage(category.Label, CreateScrollingPage(Ui.Column(24, practice, list), PageWidth));
    }

    /// <summary>A titled group of rows with a note under it, as the Mac's sections have.</summary>
    private StackPanel Section(string? title, IEnumerable<UIElement> rows, string? footer)
    {
        var section = title is null ? Ui.Column(8, ListGroup.Box(rows, Theme)) : ListGroup.Create(title, rows, Theme);

        if (footer is not null)
        {
            var note = Ui.Muted(footer, Theme, Ui.CaptionSize);
            note.Margin = new Thickness(4, 0, 4, 0);
            section.Children.Add(note);
        }

        return section;
    }

    /// <summary>A row that starts something when clicked: its icon, what it is, a badge, and a play sign.</summary>
    private Button LaunchRow(UIElement icon, string title, string detail, string? badge, Action start)
    {
        var suffixes = new List<UIElement>();

        if (badge is not null)
        {
            var badgeText = Ui.Muted(badge, Theme, 12);
            suffixes.Add(new Border
            {
                Child = badgeText,
                Background = new SolidColorBrush(Theme.Mix(Theme.Surface, Theme.Ink, 0.08)),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(8, 1, 8, 2),
                VerticalAlignment = VerticalAlignment.Center,
            });
        }

        var play = Ui.Icon(Glyphs.Play, 11);
        play.Foreground = new SolidColorBrush(Theme.Mix(Theme.Surface, Theme.Ink, 0.35));
        suffixes.Add(play);

        var row = ListRow.Create(Theme, title, detail, icon, suffixes, start, showsChevron: false);
        AutomationProperties.SetName(row, $"Start {title}");
        ToolTipService.SetToolTip(row, $"Start {title}");

        return row;
    }

    /// <summary>One exercise: clicked, it starts a session of only it; beside it, the heart and the thumbs-down.</summary>
    private Grid ExerciseLaunchRow(ExerciseInfo exercise)
    {
        var detail = exercise.CanBeHeard
            ? exercise.Description.Length > 0 ? exercise.Description : exercise.Trains
            : "Needs a Japanese voice on this device";
        var focus = new SessionFocus(ExerciseId: exercise.Id);
        var start = ListRow.Create(Theme, exercise.Name, detail, null, [], () => Navigator.StartSession(focus: focus), showsChevron: false);
        start.IsEnabled = exercise.CanBeHeard;
        AutomationProperties.SetName(start, $"Start {exercise.Name}");

        var like = PreferenceButton();
        var dislike = PreferenceButton();
        var preference = exercise.Preference;

        void Show()
        {
            ShowPreference(like, "\uE006", "\uE00B", "Like", preference == "like", Theme.ParseColor("#EC3C6C"), exercise.Name);
            ShowPreference(dislike, "\uE8E0", "\uE19E", "Dislike", preference == "dislike", Theme.Ink, exercise.Name);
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
            catch (Exception error) when (error is EngineException or JsonException)
            {
                preference = previous;
                Show();
                await Navigator.ShowErrorAsync($"How you like “{exercise.Name}” could not be saved", error);
            }
        }

        like.Click += (_, _) => _ = PreferAsync("like");
        dislike.Click += (_, _) => _ = PreferAsync("dislike");
        Show();

        var row = new Grid();
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var buttons = Ui.Row(2, like, dislike);
        buttons.VerticalAlignment = VerticalAlignment.Center;
        buttons.Margin = new Thickness(0, 0, 12, 0);
        Grid.SetColumn(buttons, 1);
        row.Children.Add(start);
        row.Children.Add(buttons);

        return row;
    }

    private static Button PreferenceButton() => new()
    {
        Width = 32,
        Height = 32,
        Padding = new Thickness(0),
        CornerRadius = new CornerRadius(16),
        Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
        BorderThickness = new Thickness(0),
    };

    private void ShowPreference(Button button, string glyph, string chosenGlyph, string label, bool isChosen, global::Windows.UI.Color chosenColor, string exerciseName)
    {
        var icon = Ui.Icon(isChosen ? chosenGlyph : glyph, 15);
        icon.Foreground = new SolidColorBrush(isChosen ? chosenColor : Theme.Mix(Theme.Surface, Theme.Ink, 0.4));
        button.Content = icon;
        var name = isChosen ? $"{label}d “{exerciseName}”. Click to undo." : $"{label} “{exerciseName}”";
        ToolTipService.SetToolTip(button, name);
        AutomationProperties.SetName(button, $"{label} {exerciseName}");
    }

    // Icons: the small coloured squares before a row, as in the Mac's System Settings.

    private static Border IconTile(UIElement content, string color) => new()
    {
        Child = content,
        Width = 24,
        Height = 24,
        CornerRadius = new CornerRadius(6),
        Background = new SolidColorBrush(Theme.ParseColor(color)),
    };

    private static Border SymbolIcon(string glyph, string color)
    {
        var icon = Ui.Icon(glyph, 13);
        icon.Foreground = new SolidColorBrush(Microsoft.UI.Colors.White);
        icon.HorizontalAlignment = HorizontalAlignment.Center;
        icon.VerticalAlignment = VerticalAlignment.Center;

        return IconTile(icon, color);
    }

    private static Border TextIcon(string text, string color)
    {
        var label = new TextBlock
        {
            Text = text,
            FontSize = 13,
            FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(Microsoft.UI.Colors.White),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };

        return IconTile(label, color);
    }

    private static Border SessionTypeIcon(string id) => id switch
    {
        "smart" => SymbolIcon("\uE734", "#1F74F0"),
        "writer" => SymbolIcon(Glyphs.Pencil, "#F28A00"),
        "reader" => SymbolIcon(Glyphs.Reading, "#1FA8B0"),
        "listener" => SymbolIcon("\uE7F6", "#EC3C6C"),
        "five-way" => SymbolIcon("\uE8B1", "#9A4FD8"),
        "rescue" => SymbolIcon("\uE81D", "#E9372A"),
        _ => SymbolIcon(Glyphs.Options, "#82828A"),
    };

    private static Border CategoryIcon(string category) => category switch
    {
        "recognition" => SymbolIcon("\uE890", "#5856D6"),
        "reading" => SymbolIcon(Glyphs.Reading, "#1FA8B0"),
        "writing" => SymbolIcon(Glyphs.Pencil, "#F28A00"),
        "listening" => SymbolIcon("\uE7F6", "#EC3C6C"),
        "vocabulary" => SymbolIcon("\uE8BD", "#2FB452"),
        "structure" => SymbolIcon("\uE8A9", "#9C7A56"),
        "recall" => SymbolIcon("\uEA80", "#9A4FD8"),
        _ => SymbolIcon(Glyphs.Options, "#82828A"),
    };

    // Exercise Settings

    /// <summary>
    /// Everything that shapes automatic sessions, on one page: which session type Start Learning uses,
    /// its length, its kinds and their weights, its exercises, how likes and dislikes count, and the
    /// settings of every session.
    /// </summary>
    private FrameworkElement CreateSettingsPage()
    {
        var column = Ui.Column(24, Ui.Muted("Getting ready…", Theme));
        var page = stack.CreatePage("Exercise Settings", CreateScrollingPage(column, PageWidth));
        _ = FillSettingsAsync(column);

        return page;
    }

    private async Task FillSettingsAsync(StackPanel column)
    {
        SessionTypeEditing editing;
        JsonElement values;
        var sections = new List<(string Title, UIElement Group)>();

        try
        {
            profiles = await App.Engine.SendAsync<ProfilesState>("profiles");
            var detailJson = await App.Engine.SendAsync("profile.get", new { id = profiles.ActiveProfileId });
            editing = new SessionTypeEditing(App.Engine, detailJson, saved: () => homeIsStale = true, failed: Navigator.ShowErrorAsync);
            values = (await App.Engine.SendAsync("settings")).GetProperty("values").Clone();
            var settingsView = new SettingsView(App, Navigator);

            foreach (var section in learningSections)
            {
                sections.Add((section.Title, await settingsView.CreateLearningSectionAsync(section.Id)));
            }
        }
        catch (Exception error) when (error is EngineException or JsonException)
        {
            await Navigator.ShowErrorAsync("Exercise Settings could not be opened", error);

            return;
        }

        column.Children.Clear();
        var activeId = profiles.ActiveProfileId;

        // Session type
        var typeRows = new List<UIElement>
        {
            ChoiceRow("Start Learning Uses", profiles.Profiles.Select(profile => new NamedChoice(profile.Id, profile.Name)).ToList(), activeId, id => _ = ActivateAsync(id, column)),
        };

        if (!editing.IsBuiltIn)
        {
            var nameBox = new TextBox { Text = editing.Text("name", ""), MinWidth = 200 };
            var save = Ui.QuietButton("Save", async (_, _) =>
            {
                var name = nameBox.Text.Trim();

                if (name.Length > 0)
                {
                    await editing.SaveAsync(profile => profile["name"] = name, "The session type could not be renamed");
                }
            });
            typeRows.Add(SettingRow("Name", "", Ui.Row(8, nameBox, save)));
        }

        var typeButtons = Ui.Row(8, Ui.QuietButton("Make a Copy", (_, _) => _ = CopyAsync(activeId, column)));

        if (!editing.IsBuiltIn)
        {
            var delete = Ui.QuietButton("Delete…", (_, _) => _ = DeleteAsync(activeId, editing.Text("name", ""), column));
            delete.Foreground = new SolidColorBrush(Theme.Missed);
            typeButtons.Children.Add(delete);
        }

        typeButtons.HorizontalAlignment = HorizontalAlignment.Right;
        var typeSection = Section("Session Type", typeRows, null);
        typeSection.Children.Add(typeButtons);
        typeSection.Children.Add(Note("Start Learning uses this session type, and the settings below belong to it. Each session type keeps its own."));
        column.Children.Add(typeSection);

        // Session
        var sourceLabel = editing.Choices("source").FirstOrDefault(choice => choice.Value == editing.Text("source", "new-and-known"))?.Label ?? "";
        column.Children.Add(Section("Session",
        [
            NumberRow("Questions", "", editing.Number("questionCount", 20), 5, 100, 5, value =>
                _ = editing.SaveAsync(profile => profile["questionCount"] = value, "The length could not be changed")),
            ChoiceRow("Difficulty", editing.Choices("difficulty"), editing.Text("difficulty", "adaptive"), value =>
                _ = editing.SaveAsync(profile => profile["difficulty"] = value, "The difficulty could not be changed")),
            SliderRow("Recall from Memory", "Low: mostly choosing from options. High: mostly answering with nothing to choose from.",
                editing.Number("recallShare", 50), 0, 10, value => $"{value}%", value =>
                    _ = editing.SaveAsync(profile => profile["recallShare"] = value, "Recall from memory could not be changed")),
            SwitchRow("Lean toward Weak Skills", "Moves the mix toward what you forget", editing.Flag("adaptsToWeakSkills"), isOn =>
                _ = editing.SaveAsync(profile => profile["adaptsToWeakSkills"] = isOn, "The mix could not be changed")),
            ListRow.Create(Theme, "Characters", "Which ones, in which order, and which skills", null, [ListRow.Detail(sourceLabel, Theme)], () =>
            {
                var characters = Ui.Column(18);
                FillCharacters(characters, editing);
                stack.Push(stack.CreatePage("Characters", CreateScrollingPage(characters, PageWidth)));
            }),
        ], null));

        // Categories and their weights
        var weightsBox = ListGroup.Box([], Theme);
        var weightsSection = Ui.Column(8, Ui.Heading("Selection Weights", Theme, Ui.BodySize), weightsBox,
            Note("How much of a session each category takes. The weights are relative; the percentage is the part of a session."));

        void FillWeights()
        {
            var rows = editing.Categories.Where(category => editing.Share(category.Value) > 0).Select(category =>
            {
                var value = category.Value;

                return (UIElement)SliderRow(category.Label, "", editing.Share(value), 5, 5, share => editing.DescribeShare(value, share), share =>
                    _ = editing.SaveAsync(profile => SessionTypeEditing.SetEntry(profile, "categoryShares", value, share), "The weights could not be changed"));
            }).ToList();

            var index = weightsSection.Children.IndexOf(weightsBox);
            weightsBox = ListGroup.Box(rows, Theme);
            weightsSection.Children[index] = weightsBox;
            weightsSection.Visibility = rows.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        var kinds = editing.Categories.Select(category =>
        {
            var value = category.Value;
            var label = category.Label;
            var row = SwitchRow(label, category.Description, editing.Share(value) > 0, isOn => _ = ToggleCategoryAsync(isOn));
            var icon = CategoryIcon(value);
            icon.Margin = new Thickness(0, 0, 12, 0);
            icon.VerticalAlignment = VerticalAlignment.Center;
            // The icon before the title, as in the Mac's list of categories.
            var label2 = (StackPanel)row.Children[0];
            row.Children.Remove(label2);
            var start = Ui.Row(0, icon, label2);
            start.VerticalAlignment = VerticalAlignment.Center;
            row.Children.Insert(0, start);

            async Task ToggleCategoryAsync(bool isOn)
            {
                await editing.SaveAsync(profile => SessionTypeEditing.SetEntry(profile, "categoryShares", value, isOn ? ShareWhenTurnedOn : 0),
                    isOn ? $"{label} could not be turned on" : $"{label} could not be turned off");
                FillWeights();
            }

            return (UIElement)row;
        });
        column.Children.Add(Section("Categories", kinds, "A category that is off never comes up in this session type. You can still practise it from the library."));
        FillWeights();
        column.Children.Add(weightsSection);

        // Individual exercises
        var summary = ListRow.Detail(ExercisesSummary(editing), Theme);
        column.Children.Add(Section("Individual Exercises",
        [
            ListRow.Create(Theme, "Exercises", "Each one on or off, how often it comes, and how many times at least", null, [summary], () =>
            {
                var list = Ui.Column(18);
                FillExercises(list, editing);
                stack.Push(stack.CreatePage("Exercises", CreateScrollingPage(list, PageWidth)), left: () => summary.Text = ExercisesSummary(editing));
            }),
        ], "An exercise that is off is left out of automatic sessions, but stays in the library, where you can still start it yourself."));

        // Likes and dislikes
        var exerciseValues = values.TryGetProperty("exercises", out var stored) ? stored : default;
        var favorsLiked = exerciseValues.ValueKind != JsonValueKind.Object || !exerciseValues.TryGetProperty("favorsLiked", out var favors) || favors.GetBoolean();
        var dislikedHandling = exerciseValues.ValueKind == JsonValueKind.Object && exerciseValues.TryGetProperty("dislikedHandling", out var handling) ? handling.GetString() ?? "less" : "less";
        NamedChoice[] dislikedChoices = [new("less", "Come less often"), new("exclude", "Never come automatically")];
        column.Children.Add(Section("Likes and Dislikes",
        [
            SwitchRow("Liked Exercises Come More Often", "Exercises with a heart get a higher priority", favorsLiked, isOn =>
                _ = ChangePreferencesAsync(new Dictionary<string, object?> { ["favorsLiked"] = isOn })),
            ChoiceRow("Disliked Exercises", dislikedChoices, dislikedHandling, value =>
                _ = ChangePreferencesAsync(new Dictionary<string, object?> { ["dislikedHandling"] = value }), "Exercises with a thumbs-down"),
        ], "These shape the automatic choice only. Exercises that are off stay off, and exercises a session type always includes stay in."));

        // Every session
        for (var index = 0; index < sections.Count; index++)
        {
            var (title, group) = sections[index];
            var section = Ui.Column(8, Ui.Heading(title, Theme, Ui.BodySize), group);

            if (index == 0)
            {
                section.Children.Add(Note("This applies to every session, whichever its type."));
            }

            column.Children.Add(section);
        }
    }

    private TextBlock Note(string text)
    {
        var note = Ui.Muted(text, Theme, Ui.CaptionSize);
        note.Margin = new Thickness(4, 0, 4, 0);

        return note;
    }

    private async Task ChangePreferencesAsync(Dictionary<string, object?> changes)
    {
        try
        {
            await App.Engine.SendAsync("exercises.preferences", changes);
        }
        catch (EngineException error)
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

    private async Task ActivateAsync(string id, StackPanel column)
    {
        try
        {
            await App.Engine.SendAsync("profile.activate", new { id });
            homeIsStale = true;
            await FillSettingsAsync(column);
        }
        catch (EngineException error)
        {
            await Navigator.ShowErrorAsync("The session type could not be chosen", error);
        }
    }

    private async Task CopyAsync(string id, StackPanel column)
    {
        try
        {
            var copied = await App.Engine.SendAsync("profile.copy", new { id });
            var copiedId = copied.GetProperty("profile").GetProperty("id").GetString()!;
            await ActivateAsync(copiedId, column);
        }
        catch (EngineException error)
        {
            await Navigator.ShowErrorAsync("The session type could not be copied", error);
        }
    }

    private async Task DeleteAsync(string id, string name, StackPanel column)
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
            await FillSettingsAsync(column);
        }
        catch (EngineException error)
        {
            await Navigator.ShowErrorAsync("The session type could not be deleted", error);
        }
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
        }.ClosedByClickOutside().OpeningSmoothly(Theme.UsesAnimations);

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

    private Grid ChoiceRow(string title, IReadOnlyList<NamedChoice> choices, string value, Action<string> change, string fixedDescription = "")
    {
        var box = new ComboBox { MinWidth = 180 };

        foreach (var choice in choices)
        {
            box.Items.Add(new ComboBoxItem { Content = choice.Label, Tag = choice.Value });
        }

        var chosenIndex = choices.ToList().FindIndex(choice => choice.Value == value);
        box.SelectedIndex = Math.Max(0, chosenIndex);
        string Describe(int index) => fixedDescription.Length > 0 ? fixedDescription : index >= 0 ? choices[index].Description : "";
        var description = Ui.Muted(Describe(chosenIndex), Theme, Ui.CaptionSize);
        description.Visibility = description.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;

        box.SelectionChanged += (_, _) =>
        {
            var index = box.SelectedIndex;

            if (index >= 0 && index < choices.Count && choices[index].Value != value)
            {
                value = choices[index].Value;
                description.Text = Describe(index);
                description.Visibility = description.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
                change(value);
            }
        };

        return SettingRow(title, description, box);
    }

    /// <summary>A slider up to 100 that saves once it rests, with its value beside the title.</summary>
    private StackPanel SliderRow(string title, string description, int value, int minimum, int step, Func<int, string> format, Action<int> commit)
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

        var slider = new Slider { Minimum = minimum, Maximum = 100, StepFrequency = step, SnapsTo = SliderSnapsTo.StepValues, Value = value };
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
