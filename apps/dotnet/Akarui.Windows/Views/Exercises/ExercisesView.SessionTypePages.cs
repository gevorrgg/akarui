using System.Text.Json.Nodes;
using Akarui.Shared.Protocol;
using Akarui.Windows.Controls;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;

namespace Akarui.Windows.Views;

/// <summary>
/// The pages Exercise Settings opens for the session type in use: its characters and skills, and
/// every exercise on or off with how often it comes.
/// </summary>
public sealed partial class ExercisesView
{
    // Characters

    /// <summary>Which characters a session takes, in which order, and what is practised about them.</summary>
    private StackPanel CreateCharactersPage(SessionTypeEditing sessionType)
    {
        return Ui.Column(18, CharacterChoicesGroup(sessionType), SkillsGroup(sessionType));
    }

    /// <summary>Where the characters come from (with the learner's own kanji when chosen), their order and limits.</summary>
    private Border CharacterChoicesGroup(SessionTypeEditing sessionType)
    {
        var source = sessionType.Text("source", "new-and-known");
        var ownKanjiBox = new TextBox { Text = sessionType.Text("customSymbols", ""), MinWidth = 220, FontFamily = Theme.CharacterFont, Language = "ja" };
        AutomationProperties.SetName(ownKanjiBox, "Kanji");
        var saveOwnKanji = Ui.QuietButton("Save", (_, _) =>
            _ = sessionType.SaveAsync(profile => profile["customSymbols"] = ownKanjiBox.Text, "Your list of kanji could not be changed"));
        var ownKanjiRow = SettingRows.SettingRow(Theme, "Kanji", "", Ui.Row(8, ownKanjiBox, saveOwnKanji));
        ownKanjiRow.Visibility = source == "custom" ? Visibility.Visible : Visibility.Collapsed;

        return ExerciseRows.FlatRows(
        [
            SettingRows.ChoiceRow(Theme, "Take Them From", sessionType.Choices("source"), source, value =>
            {
                ownKanjiRow.Visibility = value == "custom" ? Visibility.Visible : Visibility.Collapsed;
                _ = sessionType.SaveAsync(profile => profile["source"] = value, "Where characters come from could not be changed");
            }),
            ownKanjiRow,
            SettingRows.ChoiceRow(Theme, "Order of New Ones", sessionType.Choices("order"), sessionType.Text("order", "recommended"), value =>
                _ = sessionType.SaveAsync(profile => profile["order"] = value, "The order could not be changed")),
            SettingRows.NumberRow(Theme, "Most Strokes", "0 means no limit", sessionType.Number("maximumStrokes", 0), 0, 24, 1, value =>
                _ = sessionType.SaveAsync(profile => profile["maximumStrokes"] = value, "The most strokes could not be changed")),
            SettingRows.SwitchRow(Theme, "Skip Mastered Ones", "", sessionType.Flag("skipsMastered"), isOn =>
                _ = sessionType.SaveAsync(profile => profile["skipsMastered"] = isOn, "Which characters come could not be changed")),
        ], Theme);
    }

    /// <summary>A chip per skill; the last one on cannot be turned off.</summary>
    private StackPanel SkillsGroup(SessionTypeEditing sessionType)
    {
        var chips = new WrapPanel { Spacing = 8 };
        var chipButtons = new List<(string Skill, ToggleButton Button)>();

        // Showing the saved skills toggles the chips; that must not count as the learner's change.
        var isShowingSavedSkills = false;

        void ShowSavedSkills()
        {
            isShowingSavedSkills = true;
            var enabledSkills = sessionType.Texts("enabledSkills");

            foreach (var (skill, button) in chipButtons)
            {
                var isOn = enabledSkills.Contains(skill);
                var isTheLastOneOn = enabledSkills.Count == 1 && isOn;
                button.IsChecked = isOn;
                button.IsEnabled = !isTheLastOneOn;
            }

            isShowingSavedSkills = false;
        }

        async Task SaveChosenSkillsAsync()
        {
            var chosenSkills = chipButtons.Where(entry => entry.Button.IsChecked == true).Select(entry => entry.Skill).ToList();
            var skillsArray = new JsonArray(chosenSkills.Select(skill => JsonValue.Create(skill)).ToArray<JsonNode?>());
            await sessionType.SaveAsync(profile => profile["enabledSkills"] = skillsArray, "The skills could not be changed");
            ShowSavedSkills();
        }

        foreach (var skill in sessionType.Skills)
        {
            var button = new ToggleButton { Content = skill.Label, CornerRadius = new CornerRadius(16), Padding = new Thickness(14, 5, 14, 6) };
            ToolTipService.SetToolTip(button, skill.Description);
            button.Click += async (_, _) =>
            {
                if (isShowingSavedSkills)
                {
                    return;
                }

                await SaveChosenSkillsAsync();
            };
            chipButtons.Add((skill.Value, button));
            chips.Children.Add(button);
        }

        ShowSavedSkills();

        return Ui.Column(8,
            Ui.Heading("Skills", Theme, Ui.BodySize),
            Ui.Muted("What is practised about each character. At least one stays on.", Theme, Ui.CaptionSize),
            chips);
    }

    // Exercises

    /// <summary>Every exercise of the session type, by kind: one line each, its options behind a button beside it.</summary>
    private StackPanel CreateSessionExercisesPage(SessionTypeEditing sessionType)
    {
        var page = Ui.Column(18);

        foreach (var category in sessionType.Categories)
        {
            var exercisesOfCategory = exercises.Where(exercise => exercise.Category == category.Value && exercise.SuitsScript).ToList();

            if (exercisesOfCategory.Count == 0)
            {
                continue;
            }

            var group = ExerciseRows.Section(Theme, category.Label, exercisesOfCategory.Select(exercise => (UIElement)SessionExerciseRow(exercise, sessionType)), null);

            if (sessionType.Share(category.Value) == 0)
            {
                // Under the heading, above the rows.
                group.Children.Insert(1, Ui.Muted($"{category.Label} is at 0 in the mix, so these are not asked.", Theme, Ui.CaptionSize));
            }

            page.Children.Add(group);
        }

        return page;
    }

    /// <summary>One exercise: on or off, and, behind a button, how often and how many times at least.</summary>
    private Grid SessionExerciseRow(ExerciseInfo exercise, SessionTypeEditing sessionType)
    {
        var detailText = Ui.Muted("", Theme, Ui.CaptionSize);
        var toggle = new ToggleSwitch { OnContent = "", OffContent = "", MinWidth = 0, IsEnabled = exercise.CanBeHeard };
        AutomationProperties.SetName(toggle, exercise.Name);
        Button? optionsButton = null;

        bool IsOn() => sessionType.IsEnabled(exercise.Id) && exercise.CanBeHeard;

        void ShowSaved()
        {
            var isOn = IsOn();
            toggle.IsOn = isOn;
            optionsButton!.Visibility = isOn ? Visibility.Visible : Visibility.Collapsed;
            detailText.Text = SessionExerciseDetail(exercise, sessionType, isOn);
            detailText.Visibility = detailText.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        optionsButton = Ui.IconButton(Glyphs.Options, $"Options: {exercise.Name}", (_, _) => _ = ShowExerciseOptionsAsync(exercise, sessionType, ShowSaved), 32);
        ShowSaved();

        toggle.Toggled += async (_, _) =>
        {
            var turnsOn = toggle.IsOn;

            // ShowSaved also sets the switch; only the learner's own change is saved.
            if (turnsOn == IsOn())
            {
                return;
            }

            await sessionType.SaveAsync(profile => SessionTypeEditing.SetEnabled(profile, exercise.Id, turnsOn), $"“{exercise.Name}” could not be changed");
            ShowSaved();
        };

        return SettingRows.SettingRow(Theme, exercise.Name, detailText, Ui.Row(4, optionsButton, toggle), ExerciseIcons.Category(Theme, exercise.Id));
    }

    /// <summary>What the exercise trains, then how often it comes and its minimum when they differ from the usual.</summary>
    private static string SessionExerciseDetail(ExerciseInfo exercise, SessionTypeEditing sessionType, bool isOn)
    {
        if (!exercise.CanBeHeard)
        {
            return ExerciseRows.NeedsJapaneseVoice;
        }

        var parts = new List<string>();

        if (exercise.Trains.Length > 0)
        {
            parts.Add(exercise.Trains);
        }

        var frequency = sessionType.Frequency(exercise.Id);
        var chosenFrequency = sessionType.Choices("frequency").FirstOrDefault(choice => choice.Value == frequency);

        if (isOn && frequency != "normal" && chosenFrequency is not null)
        {
            parts.Add(chosenFrequency.Label);
        }

        var minimumCount = sessionType.ExactCount(exercise.Id);

        if (isOn && minimumCount > 0)
        {
            parts.Add($"always {minimumCount}×");
        }

        return string.Join(" · ", parts);
    }

    /// <summary>A dialog with how often the exercise comes and how many times at least; the row shows the result once it closes.</summary>
    private async Task ShowExerciseOptionsAsync(ExerciseInfo exercise, SessionTypeEditing sessionType, Action showResult)
    {
        var failure = $"How often “{exercise.Name}” comes could not be changed";
        var content = Ui.Column(12,
            Ui.Muted("Every session asks it at least that many times, whatever the mix.", Theme, Ui.CaptionSize),
            ExerciseRows.FlatRows(
            [
                SettingRows.ChoiceRow(Theme, "How Often", sessionType.Choices("frequency"), sessionType.Frequency(exercise.Id), value =>
                    _ = sessionType.SaveAsync(profile => SessionTypeEditing.SetEntry(profile, "exerciseFrequencies", exercise.Id, value), failure)),
                SettingRows.NumberRow(Theme, "Always Include", "0 means no minimum", sessionType.ExactCount(exercise.Id), 0, 50, 1, value =>
                    _ = sessionType.SaveAsync(profile => SessionTypeEditing.SetEntry(profile, "exactQuestionCounts", exercise.Id, value), failure)),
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
        showResult();
    }
}
