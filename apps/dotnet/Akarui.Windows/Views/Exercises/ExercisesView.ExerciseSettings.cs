using System.Text.Json;
using Akarui.Shared;
using Akarui.Shared.Protocol;
using Akarui.Windows.Controls;
using Akarui.Windows.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Akarui.Windows.Views;

/// <summary>
/// Exercise Settings: everything that shapes automatic sessions, on one page. Which session type
/// Start Learning uses, its length, its kinds and their weights, its exercises, how likes and dislikes
/// count, and the settings of every session.
/// </summary>
public sealed partial class ExercisesView
{
    /// <summary>A kind turned back on starts with a modest weight, which the learner can then move.</summary>
    private const int ShareWhenTurnedOn = 15;

    /// <summary>What the page needs from the engine before it can show anything.</summary>
    private sealed record ExerciseSettingsContent(
        SessionTypeEditing SessionType,
        LikingRules LikingRules,
        List<(string Title, UIElement Group)> EverySessionGroups);

    private FrameworkElement CreateSettingsPage()
    {
        var settingsColumn = Ui.Column(24, Ui.Muted("Getting ready…", Theme));
        var page = SubPage("Exercise Settings", settingsColumn);
        _ = FillSettingsAsync(settingsColumn);

        return page;
    }

    /// <summary>Fills the page again from what is saved; also after another session type is chosen.</summary>
    private async Task FillSettingsAsync(StackPanel settingsColumn)
    {
        var content = await LoadSettingsContentAsync();

        if (content is null)
        {
            return;
        }

        var sessionType = content.SessionType;
        settingsColumn.Children.Clear();
        settingsColumn.Children.Add(SessionTypeSection(sessionType, settingsColumn));
        settingsColumn.Children.Add(SessionShapeSection(sessionType));

        foreach (var section in CategoriesAndWeightsSections(sessionType))
        {
            settingsColumn.Children.Add(section);
        }

        settingsColumn.Children.Add(IndividualExercisesSection(sessionType));
        settingsColumn.Children.Add(LikesAndDislikesSection(content.LikingRules));
        AppendEverySessionSections(settingsColumn, content.EverySessionGroups);
    }

    /// <summary>Asks the engine for the active session type, the liking rules and the settings of every session; null when that failed.</summary>
    private async Task<ExerciseSettingsContent?> LoadSettingsContentAsync()
    {
        try
        {
            profiles = await App.Engine.SendAsync<ProfilesState>("profiles");
            var detailJson = await App.Engine.SendAsync("profile.get", new { id = profiles.ActiveProfileId });
            var sessionType = new SessionTypeEditing(App.Engine, detailJson, saved: () => homeIsStale = true, failed: Navigator.ShowErrorAsync);
            var settings = await App.Engine.SendAsync<SettingsForm>("settings");
            var everySessionGroups = CreateEverySessionGroups(settings);

            return new ExerciseSettingsContent(sessionType, LikingRules.FromSettingsValues(settings.Values), everySessionGroups);
        }
        catch (Exception error) when (error is EngineException or JsonException)
        {
            await Navigator.ShowErrorAsync("Exercise Settings could not be opened", error);

            return null;
        }
    }

    /// <summary>The learning groups of Settings with their titles, which this page shows above them.</summary>
    private List<(string Title, UIElement Group)> CreateEverySessionGroups(SettingsForm settings)
    {
        var settingsView = new SettingsView(App, Navigator);
        var groups = new List<(string Title, UIElement Group)>();

        foreach (var section in settings.Sections.Where(section => section.IsForLearning))
        {
            groups.Add((section.Title, settingsView.CreateLearningSection(section, settings.Values)));
        }

        return groups;
    }

    // Session type

    /// <summary>Which session type Start Learning uses, its name if it is the learner's own, and Make a Copy and Delete.</summary>
    private StackPanel SessionTypeSection(SessionTypeEditing sessionType, StackPanel settingsColumn)
    {
        var activeId = profiles.ActiveProfileId;
        var sessionTypeChoices = profiles.Profiles.Select(profile => new NamedChoice(profile.Id, profile.Name)).ToList();
        var rows = new List<UIElement>
        {
            SettingRows.ChoiceRow(Theme, "Start Learning Uses", sessionTypeChoices, activeId, id => _ = ActivateSessionTypeAsync(id, settingsColumn), icon: ExerciseIcons.SessionType(Theme, activeId)),
        };

        if (!sessionType.IsBuiltIn)
        {
            rows.Add(SessionTypeNameRow(sessionType));
        }

        var section = ExerciseRows.Section(Theme, "Session Type", rows, null);
        section.Children.Add(SessionTypeButtons(sessionType, activeId, settingsColumn));
        section.Children.Add(ExerciseRows.Note(Theme, "Start Learning uses this session type, and the settings below belong to it. Each session type keeps its own."));

        return section;
    }

    private Grid SessionTypeNameRow(SessionTypeEditing sessionType)
    {
        var nameBox = new TextBox { Text = sessionType.Text("name", ""), MinWidth = 200 };
        var saveButton = Ui.QuietButton("Save", async (_, _) =>
        {
            var name = nameBox.Text.Trim();

            if (name.Length == 0)
            {
                return;
            }

            await sessionType.SaveAsync(profile => profile["name"] = name, "The session type could not be renamed");
        });

        return SettingRows.SettingRow(Theme, "Name", "", Ui.Row(8, nameBox, saveButton));
    }

    /// <summary>Make a Copy, and for a session type of the learner's own, Delete.</summary>
    private StackPanel SessionTypeButtons(SessionTypeEditing sessionType, string activeId, StackPanel settingsColumn)
    {
        var buttons = Ui.Row(8, Ui.QuietButton("Make a Copy", (_, _) => _ = CopySessionTypeAsync(activeId, settingsColumn)));

        if (!sessionType.IsBuiltIn)
        {
            var delete = Ui.QuietButton("Delete…", (_, _) => _ = DeleteSessionTypeAsync(activeId, sessionType.Text("name", ""), settingsColumn));
            delete.Foreground = new SolidColorBrush(Theme.Missed);
            buttons.Children.Add(delete);
        }

        buttons.HorizontalAlignment = HorizontalAlignment.Right;

        return buttons;
    }

    private async Task ActivateSessionTypeAsync(string id, StackPanel settingsColumn)
    {
        try
        {
            await App.Engine.SendAsync("profile.activate", new { id });
            homeIsStale = true;
            await FillSettingsAsync(settingsColumn);
        }
        catch (EngineException error)
        {
            await Navigator.ShowErrorAsync("The session type could not be chosen", error);
        }
    }

    /// <summary>Copies the session type and makes the copy the one Start Learning uses.</summary>
    private async Task CopySessionTypeAsync(string id, StackPanel settingsColumn)
    {
        try
        {
            var copied = await App.Engine.SendAsync("profile.copy", new { id });
            var copiedId = copied.GetProperty("profile").GetProperty("id").GetString()!;
            await ActivateSessionTypeAsync(copiedId, settingsColumn);
        }
        catch (EngineException error)
        {
            await Navigator.ShowErrorAsync("The session type could not be copied", error);
        }
    }

    private async Task DeleteSessionTypeAsync(string id, string name, StackPanel settingsColumn)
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
            await FillSettingsAsync(settingsColumn);
        }
        catch (EngineException error)
        {
            await Navigator.ShowErrorAsync("The session type could not be deleted", error);
        }
    }

    // Session

    /// <summary>The length, difficulty and recall of a session, and the link to its characters.</summary>
    private StackPanel SessionShapeSection(SessionTypeEditing sessionType)
    {
        var charactersLink = new LinkRow(Theme, "Characters", "Which ones, in which order, and which skills", CharacterSourceLabel(sessionType), () =>
            stack.Push(SubPage("Characters", CreateCharactersPage(sessionType))));

        return ExerciseRows.Section(Theme, "Session",
        [
            SettingRows.NumberRow(Theme, "Questions", "", sessionType.Number("questionCount", 20), 5, 100, 5, value =>
                _ = sessionType.SaveAsync(profile => profile["questionCount"] = value, "The length could not be changed")),
            SettingRows.ChoiceRow(Theme, "Difficulty", sessionType.Choices("difficulty"), sessionType.Text("difficulty", "adaptive"), value =>
                _ = sessionType.SaveAsync(profile => profile["difficulty"] = value, "The difficulty could not be changed")),
            SettingRows.SliderRow(Theme, "Recall from Memory", "Low: mostly choosing from options. High: mostly answering with nothing to choose from.",
                sessionType.Number("recallShare", 50), sessionType.Recommended?.RecallShare, 0, 10, value => $"{value}%", value =>
                    _ = sessionType.SaveAsync(profile => profile["recallShare"] = value, "Recall from memory could not be changed")),
            SettingRows.SwitchRow(Theme, "Lean toward Weak Skills", "Moves the mix toward what you forget", sessionType.Flag("adaptsToWeakSkills"), isOn =>
                _ = sessionType.SaveAsync(profile => profile["adaptsToWeakSkills"] = isOn, "The mix could not be changed")),
            charactersLink.Row,
        ], null);
    }

    private static string CharacterSourceLabel(SessionTypeEditing sessionType)
    {
        var source = sessionType.Text("source", "new-and-known");

        return sessionType.Choices("source").FirstOrDefault(choice => choice.Value == source)?.Label ?? "";
    }

    // Categories and their weights

    /// <summary>
    /// The kinds of exercise, each on or off, then the weights of the kinds that are on. Turning a kind
    /// on or off shows the weights again.
    /// </summary>
    private IEnumerable<UIElement> CategoriesAndWeightsSections(SessionTypeEditing sessionType)
    {
        var weights = new SelectionWeights(Theme, sessionType);
        var categoryRows = sessionType.Categories.Select(category => (UIElement)CategorySwitchRow(sessionType, category, weights)).ToList();
        var categoriesSection = ExerciseRows.Section(Theme, "Categories", categoryRows, "A category that is off never comes up in this session type. You can still practise it from the library.");
        weights.ShowAgain();

        return [categoriesSection, weights.Section];
    }

    /// <summary>One kind on or off, its icon before the title; a kind turned on starts with a modest weight.</summary>
    private Grid CategorySwitchRow(SessionTypeEditing sessionType, NamedChoice category, SelectionWeights weights)
    {
        async Task TurnCategoryAsync(bool isOn)
        {
            var share = isOn ? ShareWhenTurnedOn : 0;
            var failure = isOn ? $"{category.Label} could not be turned on" : $"{category.Label} could not be turned off";
            await sessionType.SaveAsync(profile => SessionTypeEditing.SetEntry(profile, "categoryShares", category.Value, share), failure);
            weights.ShowAgain();
        }

        var isOn = sessionType.Share(category.Value) > 0;

        return SettingRows.SwitchRow(Theme, category.Label, category.Description, isOn, turnsOn => _ = TurnCategoryAsync(turnsOn), ExerciseIcons.Category(Theme, category.Value),
            turnOff => weights.SwitchOff[category.Value] = turnOff);
    }

    /// <summary>A slider for each kind that is on, and the note under them; hidden when every kind is off.</summary>
    private sealed class SelectionWeights
    {
        private readonly Theme theme;
        private readonly SessionTypeEditing sessionType;
        public Dictionary<string, Action> SwitchOff { get; } = [];
        private Border sliderBox;

        public SelectionWeights(Theme theme, SessionTypeEditing sessionType)
        {
            this.theme = theme;
            this.sessionType = sessionType;
            sliderBox = ExerciseRows.FlatRows([], theme);
            Section = Ui.Column(8, Ui.Heading("Selection Weights", theme, Ui.BodySize), sliderBox,
                ExerciseRows.Note(theme, "How much of a session each category takes. The weights are relative; the percentage is the part of a session."));
        }

        public StackPanel Section { get; }

        /// <summary>Builds the sliders again from the kinds that are on now.</summary>
        public void ShowAgain()
        {
            var rows = sessionType.Categories
                .Where(category => sessionType.Share(category.Value) > 0)
                .Select(category => (UIElement)WeightSliderRow(category))
                .ToList();

            var index = Section.Children.IndexOf(sliderBox);
            sliderBox = ExerciseRows.FlatRows(rows, theme);
            Section.Children[index] = sliderBox;
            Section.Visibility = rows.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private StackPanel WeightSliderRow(NamedChoice category)
        {
            var value = category.Value;

            return SettingRows.SliderRow(theme, category.Label, "", sessionType.Share(value), sessionType.Recommended?.CategoryShares[value],
                5, 5, share => sessionType.DescribeShare(value, share), share =>
                {
                    if (share == 0)
                    {
                        SwitchOff[value]();
                        return;
                    }

                    _ = sessionType.SaveAsync(profile => SessionTypeEditing.SetEntry(profile, "categoryShares", value, share), "The weights could not be changed");
                });
        }
    }

    // Individual exercises

    /// <summary>The link to every exercise of the session type, with how many are on beside it.</summary>
    private StackPanel IndividualExercisesSection(SessionTypeEditing sessionType)
    {
        LinkRow? exercisesLink = null;
        exercisesLink = new LinkRow(Theme, "Exercises", "Each one on or off, how often it comes, and how many times at least", ExercisesOnSummary(sessionType), () =>
            stack.Push(SubPage("Exercises", CreateSessionExercisesPage(sessionType)), left: () => exercisesLink!.ShowValue(ExercisesOnSummary(sessionType))));

        return ExerciseRows.Section(Theme, "Individual Exercises", [exercisesLink.Row],
            "An exercise that is off is left out of automatic sessions, but stays in the library, where you can still start it yourself.");
    }

    /// <summary>How many of the exercises that can be asked here are on, such as "12 of 20 on".</summary>
    private string ExercisesOnSummary(SessionTypeEditing sessionType)
    {
        var available = exercises.Where(exercise => exercise.SuitsScript && exercise.CanBeHeard).ToList();
        var used = available.Count(exercise => sessionType.IsEnabled(exercise.Id));

        return $"{used} of {available.Count} on";
    }

    // Likes and dislikes

    private StackPanel LikesAndDislikesSection(LikingRules rules)
    {
        NamedChoice[] dislikedChoices = [new("less", "Come less often"), new("exclude", "Never come automatically")];

        return ExerciseRows.Section(Theme, "Likes and Dislikes",
        [
            SettingRows.SwitchRow(Theme, "Liked Exercises Come More Often", "Exercises with a heart get a higher priority", rules.FavorsLiked, isOn =>
                _ = ChangeLikingRulesAsync(new Dictionary<string, object?> { ["favorsLiked"] = isOn })),
            SettingRows.ChoiceRow(Theme, "Disliked Exercises", dislikedChoices, rules.DislikedHandling, value =>
                _ = ChangeLikingRulesAsync(new Dictionary<string, object?> { ["dislikedHandling"] = value }), "Exercises with a thumbs-down"),
        ], "These shape the automatic choice only. Exercises that are off stay off, and exercises a session type always includes stay in.");
    }

    private async Task ChangeLikingRulesAsync(Dictionary<string, object?> changes)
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

    // Every session

    /// <summary>The settings every session uses, whatever its type; the first group carries the note that says so.</summary>
    private void AppendEverySessionSections(StackPanel settingsColumn, List<(string Title, UIElement Group)> groups)
    {
        for (var index = 0; index < groups.Count; index++)
        {
            var (title, group) = groups[index];
            var section = Ui.Column(8, Ui.Heading(title, Theme, Ui.BodySize), group);
            var isFirst = index == 0;

            if (isFirst)
            {
                section.Children.Add(ExerciseRows.Note(Theme, "This applies to every session, whichever its type."));
            }

            settingsColumn.Children.Add(section);
        }
    }
}
