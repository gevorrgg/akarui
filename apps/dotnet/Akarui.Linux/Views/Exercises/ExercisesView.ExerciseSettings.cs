using Akarui.Linux.Controls;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views;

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
    private sealed record ExerciseSettingsContent(SessionTypeEditing SessionType, LikingRules LikingRules, List<Gtk.Widget> EverySessionGroups);

    private Adw.NavigationPage CreateSettingsPage()
    {
        var settingsColumn = Ui.Column(24, Ui.Muted("Getting ready…"));
        var page = SubPage("Exercise Settings", settingsColumn);
        _ = FillSettingsAsync(settingsColumn);

        return page;
    }

    /// <summary>Fills the page again from what is saved; also after another session type is chosen.</summary>
    private async Task FillSettingsAsync(Gtk.Box settingsColumn)
    {
        var content = await LoadSettingsContentAsync();

        if (content is null)
        {
            return;
        }

        var sessionType = content.SessionType;
        Ui.RemoveAllChildren(settingsColumn);
        settingsColumn.Append(SessionTypeSection(sessionType, settingsColumn));
        settingsColumn.Append(SessionShapeSection(sessionType));

        foreach (var section in CategoriesAndWeightsSections(sessionType))
        {
            settingsColumn.Append(section);
        }

        settingsColumn.Append(IndividualExercisesSection(sessionType));
        settingsColumn.Append(LikesAndDislikesSection(content.LikingRules));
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
        catch (Exception error)
        {
            await Navigator.ShowErrorAsync("Exercise Settings could not be opened", error);

            return null;
        }
    }

    /// <summary>The learning groups of Settings, titled here because this page has no other heading for them.</summary>
    private List<Gtk.Widget> CreateEverySessionGroups(SettingsForm settings)
    {
        var settingsView = new SettingsView(App, Navigator);
        var groups = new List<Gtk.Widget>();

        foreach (var section in settings.Sections.Where(section => section.IsForLearning))
        {
            var group = settingsView.CreateLearningSection(section, settings.Values);

            if (group is Adw.PreferencesGroup preferences)
            {
                preferences.SetTitle(Ui.Escape(section.Title));
            }

            groups.Add(group);
        }

        return groups;
    }

    // Session type

    /// <summary>Which session type Start Learning uses, its name if it is the learner's own, and Make a Copy and Delete.</summary>
    private Gtk.Widget SessionTypeSection(SessionTypeEditing sessionType, Gtk.Box settingsColumn)
    {
        var activeId = profiles.ActiveProfileId;
        var group = ExerciseRows.Group("Session Type");
        var sessionTypeChoices = profiles.Profiles.Select(profile => new NamedChoice(profile.Id, profile.Name)).ToList();
        var selector = SettingRows.ChoiceRow("Start Learning Uses", sessionTypeChoices, activeId, id => _ = ActivateSessionTypeAsync(id, settingsColumn));
        selector.AddPrefix(ExerciseIcons.SessionType(activeId));
        group.Add(selector);

        if (!sessionType.IsBuiltIn)
        {
            group.Add(SessionTypeNameRow(sessionType));
        }

        var buttons = SessionTypeButtons(sessionType, activeId, settingsColumn);
        var note = "Start Learning uses this session type, and the settings below belong to it. Each session type keeps its own.";

        return ExerciseRows.Section(Ui.Column(12, group, buttons), note);
    }

    private Adw.EntryRow SessionTypeNameRow(SessionTypeEditing sessionType)
    {
        var nameRow = Adw.EntryRow.New();
        nameRow.SetTitle("Name");
        nameRow.SetText(sessionType.Text("name", ""));
        nameRow.SetShowApplyButton(true);
        nameRow.OnApply += async (_, _) =>
        {
            var name = nameRow.GetText().Trim();

            if (name.Length == 0)
            {
                return;
            }

            await sessionType.SaveAsync(profile => profile["name"] = name, "The session type could not be renamed");
            profiles = await App.Engine.SendAsync<ProfilesState>("profiles");
        };

        return nameRow;
    }

    /// <summary>Make a Copy, and for a session type of the learner's own, Delete.</summary>
    private Gtk.Box SessionTypeButtons(SessionTypeEditing sessionType, string activeId, Gtk.Box settingsColumn)
    {
        var copy = Ui.QuietButton("Make a Copy", () => _ = CopySessionTypeAsync(activeId, settingsColumn));
        copy.RemoveCssClass("pill");
        var buttons = Ui.Row(8, copy);

        if (!sessionType.IsBuiltIn)
        {
            var delete = Ui.QuietButton("Delete…", () => _ = DeleteSessionTypeAsync(activeId, sessionType.Text("name", ""), settingsColumn));
            delete.RemoveCssClass("pill");
            delete.AddCssClass("destructive-action");
            buttons.Append(delete);
        }

        buttons.SetHalign(Gtk.Align.End);

        return buttons;
    }

    private async Task ActivateSessionTypeAsync(string id, Gtk.Box settingsColumn)
    {
        try
        {
            await App.Engine.SendAsync("profile.activate", new { id });
            homeIsStale = true;
            await FillSettingsAsync(settingsColumn);
        }
        catch (Exception error)
        {
            await Navigator.ShowErrorAsync("The session type could not be chosen", error);
        }
    }

    /// <summary>Copies the session type and makes the copy the one Start Learning uses.</summary>
    private async Task CopySessionTypeAsync(string id, Gtk.Box settingsColumn)
    {
        try
        {
            var copied = await App.Engine.SendAsync("profile.copy", new { id });
            var copiedId = copied.GetProperty("profile").GetProperty("id").GetString()!;
            await ActivateSessionTypeAsync(copiedId, settingsColumn);
        }
        catch (Exception error)
        {
            await Navigator.ShowErrorAsync("The session type could not be copied", error);
        }
    }

    private async Task DeleteSessionTypeAsync(string id, string name, Gtk.Box settingsColumn)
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
        catch (Exception error)
        {
            await Navigator.ShowErrorAsync("The session type could not be deleted", error);
        }
    }

    // Session

    /// <summary>The length, difficulty and recall of a session, and the link to its characters.</summary>
    private Adw.PreferencesGroup SessionShapeSection(SessionTypeEditing sessionType)
    {
        var group = ExerciseRows.Group("Session");
        group.Add(SettingRows.NumberRow("Questions", "", sessionType.Number("questionCount", 20), 5, 100, 5, value =>
            _ = sessionType.SaveAsync(profile => profile["questionCount"] = value, "The length could not be changed")));
        group.Add(SettingRows.ChoiceRow("Difficulty", sessionType.Choices("difficulty"), sessionType.Text("difficulty", "adaptive"), value =>
            _ = sessionType.SaveAsync(profile => profile["difficulty"] = value, "The difficulty could not be changed")));
        group.Add(SettingRows.SliderRow("Recall from Memory", "Low: mostly choosing from options. High: mostly answering with nothing to choose from.",
            sessionType.Number("recallShare", 50), sessionType.Recommended?.RecallShare, 0, 10, value => $"{value}%", value =>
                _ = sessionType.SaveAsync(profile => profile["recallShare"] = value, "Recall from memory could not be changed")));
        group.Add(SettingRows.SwitchRow("Lean toward Weak Skills", "Moves the mix toward what you forget", sessionType.Flag("adaptsToWeakSkills"), isOn =>
            _ = sessionType.SaveAsync(profile => profile["adaptsToWeakSkills"] = isOn, "The mix could not be changed")));

        var charactersLink = new LinkRow("Characters", "Which ones, in which order, and which skills", CharacterSourceLabel(sessionType), () =>
            navigation.Push(SubPage("Characters", CreateCharactersPage(sessionType))));
        group.Add(charactersLink.Row);

        return group;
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
    private static IEnumerable<Gtk.Widget> CategoriesAndWeightsSections(SessionTypeEditing sessionType)
    {
        var weights = new SelectionWeights(sessionType);
        var categoriesGroup = ExerciseRows.Group("Categories");

        foreach (var category in sessionType.Categories)
        {
            categoriesGroup.Add(CategorySwitchRow(sessionType, category, weights));
        }

        weights.ShowAgain();

        return
        [
            ExerciseRows.Section(categoriesGroup, "A category that is off never comes up in this session type. You can still practise it from the library."),
            weights.Section,
        ];
    }

    /// <summary>One kind on or off; a kind turned on starts with a modest weight.</summary>
    private static Adw.SwitchRow CategorySwitchRow(SessionTypeEditing sessionType, NamedChoice category, SelectionWeights weights)
    {
        var row = SettingRows.SwitchRow(category.Label, category.Description, sessionType.Share(category.Value) > 0, isOn => _ = TurnCategoryAsync(isOn));
        row.AddPrefix(ExerciseIcons.Category(category.Value));
        weights.SwitchOff[category.Value] = () => row.SetActive(false);

        async Task TurnCategoryAsync(bool isOn)
        {
            var share = isOn ? ShareWhenTurnedOn : 0;
            var failure = isOn ? $"{category.Label} could not be turned on" : $"{category.Label} could not be turned off";
            await sessionType.SaveAsync(profile => SessionTypeEditing.SetEntry(profile, "categoryShares", category.Value, share), failure);
            weights.ShowAgain();
        }

        return row;
    }

    /// <summary>A slider for each kind that is on, and the note under them; hidden when every kind is off.</summary>
    private sealed class SelectionWeights
    {
        private readonly SessionTypeEditing sessionType;
        public Dictionary<string, Action> SwitchOff { get; } = [];
        private readonly Adw.PreferencesGroup group = ExerciseRows.Group("Selection Weights");
        private readonly List<Gtk.Widget> sliderRows = [];

        public SelectionWeights(SessionTypeEditing sessionType)
        {
            this.sessionType = sessionType;
            Section = ExerciseRows.Section(group, "How much of a session each category takes. The weights are relative; the percentage is the part of a session.");
        }

        public Gtk.Box Section { get; }

        /// <summary>Builds the sliders again from the kinds that are on now.</summary>
        public void ShowAgain()
        {
            foreach (var row in sliderRows)
            {
                group.Remove(row);
            }

            sliderRows.Clear();

            foreach (var category in sessionType.Categories.Where(category => sessionType.Share(category.Value) > 0))
            {
                var row = WeightSliderRow(category);
                group.Add(row);
                sliderRows.Add(row);
            }

            Section.SetVisible(sliderRows.Count > 0);
        }

        private Adw.PreferencesRow WeightSliderRow(NamedChoice category)
        {
            var value = category.Value;

            return SettingRows.SliderRow(category.Label, "", sessionType.Share(value), sessionType.Recommended?.CategoryShares[value],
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
    private Gtk.Widget IndividualExercisesSection(SessionTypeEditing sessionType)
    {
        LinkRow? exercisesLink = null;
        exercisesLink = new LinkRow("Exercises", "Each one on or off, how often it comes, and how many times at least", ExercisesOnSummary(sessionType), () =>
        {
            var page = SubPage("Exercises", CreateSessionExercisesPage(sessionType));
            page.OnHidden += (_, _) => exercisesLink!.ShowValue(ExercisesOnSummary(sessionType));
            navigation.Push(page);
        });

        var group = ExerciseRows.Group("Individual Exercises");
        group.Add(exercisesLink.Row);

        return ExerciseRows.Section(group, "An exercise that is off is left out of automatic sessions, but stays in the library, where you can still start it yourself.");
    }

    /// <summary>How many of the exercises that can be asked here are on, such as "12 of 20 on".</summary>
    private string ExercisesOnSummary(SessionTypeEditing sessionType)
    {
        var available = exercises.Where(exercise => exercise.SuitsScript && exercise.CanBeHeard).ToList();
        var used = available.Count(exercise => sessionType.IsEnabled(exercise.Id));

        return $"{used} of {available.Count} on";
    }

    // Likes and dislikes

    private Gtk.Widget LikesAndDislikesSection(LikingRules rules)
    {
        var group = ExerciseRows.Group("Likes and Dislikes");
        group.Add(SettingRows.SwitchRow("Liked Exercises Come More Often", "Exercises with a heart get a higher priority", rules.FavorsLiked, isOn =>
            _ = ChangeLikingRulesAsync(new Dictionary<string, object?> { ["favorsLiked"] = isOn })));

        NamedChoice[] dislikedChoices =
        [
            new("less", "Come less often", "Exercises with a thumbs-down"),
            new("exclude", "Never come automatically", "Exercises with a thumbs-down"),
        ];
        group.Add(SettingRows.ChoiceRow("Disliked Exercises", dislikedChoices, rules.DislikedHandling, value =>
            _ = ChangeLikingRulesAsync(new Dictionary<string, object?> { ["dislikedHandling"] = value })));

        return ExerciseRows.Section(group, "These shape the automatic choice only. Exercises that are off stay off, and exercises a session type always includes stay in.");
    }

    private async Task ChangeLikingRulesAsync(Dictionary<string, object?> changes)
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

    // Every session

    /// <summary>The settings every session uses, whatever its type; the first group carries the note that says so.</summary>
    private static void AppendEverySessionSections(Gtk.Box settingsColumn, List<Gtk.Widget> groups)
    {
        for (var index = 0; index < groups.Count; index++)
        {
            var isFirst = index == 0;
            settingsColumn.Append(isFirst ? ExerciseRows.Section(groups[index], "This applies to every session, whichever its type.") : groups[index]);
        }
    }
}
