using System.Text.Json.Nodes;
using Akarui.Linux.Controls;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views;

/// <summary>
/// The pages Exercise Settings opens for the session type in use: its characters and skills, and
/// every exercise on or off with how often it comes.
/// </summary>
public sealed partial class ExercisesView
{
    // Characters

    /// <summary>Which characters a session takes, in which order, and what is practised about them.</summary>
    private static Gtk.Box CreateCharactersPage(SessionTypeEditing sessionType)
    {
        return Ui.Column(18, CharacterChoicesGroup(sessionType), SkillsGroup(sessionType));
    }

    /// <summary>Where the characters come from (with the learner's own kanji when chosen), their order and limits.</summary>
    private static Adw.PreferencesGroup CharacterChoicesGroup(SessionTypeEditing sessionType)
    {
        var source = sessionType.Text("source", "new-and-known");
        var ownKanjiRow = Adw.EntryRow.New();
        ownKanjiRow.SetTitle("Kanji");
        ownKanjiRow.SetText(sessionType.Text("customSymbols", ""));
        ownKanjiRow.SetShowApplyButton(true);
        ownKanjiRow.AddCssClass("japanese");
        ownKanjiRow.SetVisible(source == "custom");
        ownKanjiRow.OnApply += (_, _) =>
            _ = sessionType.SaveAsync(profile => profile["customSymbols"] = ownKanjiRow.GetText(), "Your list of kanji could not be changed");

        var group = Adw.PreferencesGroup.New();
        group.Add(SettingRows.ChoiceRow("Take Them From", sessionType.Choices("source"), source, value =>
        {
            ownKanjiRow.SetVisible(value == "custom");
            _ = sessionType.SaveAsync(profile => profile["source"] = value, "Where characters come from could not be changed");
        }));
        group.Add(ownKanjiRow);
        group.Add(SettingRows.ChoiceRow("Order of New Ones", sessionType.Choices("order"), sessionType.Text("order", "recommended"), value =>
            _ = sessionType.SaveAsync(profile => profile["order"] = value, "The order could not be changed")));
        group.Add(SettingRows.NumberRow("Most Strokes", "0 means no limit", sessionType.Number("maximumStrokes", 0), 0, 24, 1, value =>
            _ = sessionType.SaveAsync(profile => profile["maximumStrokes"] = value, "The most strokes could not be changed")));
        group.Add(SettingRows.SwitchRow("Skip Mastered Ones", "", sessionType.Flag("skipsMastered"), isOn =>
            _ = sessionType.SaveAsync(profile => profile["skipsMastered"] = isOn, "Which characters come could not be changed")));

        return group;
    }

    /// <summary>A chip per skill; the last one on cannot be turned off.</summary>
    private static Adw.PreferencesGroup SkillsGroup(SessionTypeEditing sessionType)
    {
        var chips = Ui.WrappingRow(8);
        var chipButtons = new List<(string Skill, Gtk.ToggleButton Button)>();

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
                button.SetActive(isOn);
                button.SetSensitive(!isTheLastOneOn);
            }

            isShowingSavedSkills = false;
        }

        async Task SaveChosenSkillsAsync()
        {
            var chosenSkills = chipButtons.Where(entry => entry.Button.GetActive()).Select(entry => entry.Skill).ToList();
            var skillsArray = new JsonArray(chosenSkills.Select(skill => JsonValue.Create(skill)).ToArray<JsonNode?>());
            await sessionType.SaveAsync(profile => profile["enabledSkills"] = skillsArray, "The skills could not be changed");
            ShowSavedSkills();
        }

        foreach (var skill in sessionType.Skills)
        {
            var button = Gtk.ToggleButton.NewWithLabel(skill.Label);
            button.AddCssClass("chip");
            button.SetTooltipText(skill.Description);
            button.OnToggled += async (_, _) =>
            {
                if (isShowingSavedSkills)
                {
                    return;
                }

                await SaveChosenSkillsAsync();
            };
            chipButtons.Add((skill.Value, button));
            chips.Append(button);
        }

        ShowSavedSkills();

        var group = Adw.PreferencesGroup.New();
        group.SetTitle("Skills");
        group.SetDescription("What is practised about each character. At least one stays on.");
        group.Add(chips);

        return group;
    }

    // Exercises

    /// <summary>Every exercise of the session type, by kind: one line each, its options behind a button beside it.</summary>
    private Gtk.Box CreateSessionExercisesPage(SessionTypeEditing sessionType)
    {
        var page = Ui.Column(18);

        foreach (var category in sessionType.Categories)
        {
            var exercisesOfCategory = exercises.Where(exercise => exercise.Category == category.Value && exercise.SuitsScript).ToList();

            if (exercisesOfCategory.Count == 0)
            {
                continue;
            }

            var group = Adw.PreferencesGroup.New();
            group.SetTitle(Ui.Escape(category.Label));

            if (sessionType.Share(category.Value) == 0)
            {
                group.SetDescription(Ui.Escape($"{category.Label} is at 0 in the mix, so these are not asked."));
            }

            foreach (var exercise in exercisesOfCategory)
            {
                group.Add(SessionExerciseRow(exercise, sessionType));
            }

            page.Append(group);
        }

        return page;
    }

    /// <summary>One exercise: on or off, and, behind a button, how often and how many times at least.</summary>
    private Adw.ActionRow SessionExerciseRow(ExerciseInfo exercise, SessionTypeEditing sessionType)
    {
        var row = Adw.ActionRow.New();
        row.SetTitle(Ui.Escape(exercise.Name));
        row.AddPrefix(ExerciseIcons.Category(exercise.Id));

        var optionsButton = Ui.IconButton("emblem-system-symbolic", $"Options: {exercise.Name}", () => _ = ShowExerciseOptionsAsync(exercise, sessionType, row));
        optionsButton.SetValign(Gtk.Align.Center);

        var toggle = Gtk.Switch.New();
        toggle.SetValign(Gtk.Align.Center);
        toggle.SetSensitive(exercise.CanBeHeard);

        bool IsOn() => sessionType.IsEnabled(exercise.Id) && exercise.CanBeHeard;

        void ShowSaved()
        {
            var isOn = IsOn();
            toggle.SetActive(isOn);
            optionsButton.SetVisible(isOn);
            row.SetSubtitle(Ui.Escape(SessionExerciseDetail(exercise, sessionType, isOn)));
        }

        async Task SaveAndShowAsync(bool turnsOn)
        {
            await sessionType.SaveAsync(profile => SessionTypeEditing.SetEnabled(profile, exercise.Id, turnsOn), $"“{exercise.Name}” could not be changed");
            ShowSaved();
        }

        ShowSaved();
        // Named, not "_": a lone "_" would be the switch itself, and "_ = …" below could not discard the task.
        toggle.OnStateSet += (sender, args) =>
        {
            var turnsOn = args.State;

            if (turnsOn != IsOn())
            {
                _ = SaveAndShowAsync(turnsOn);
            }

            // Lets the switch move at once; ShowSaved puts it back if saving failed.
            return false;
        };

        row.AddSuffix(optionsButton);
        row.AddSuffix(toggle);
        row.SetActivatableWidget(toggle);

        return row;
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
    private async Task ShowExerciseOptionsAsync(ExerciseInfo exercise, SessionTypeEditing sessionType, Adw.ActionRow row)
    {
        var failure = $"How often “{exercise.Name}” comes could not be changed";
        var group = Adw.PreferencesGroup.New();
        group.SetDescription("Every session asks it at least that many times, whatever the mix.");
        group.Add(SettingRows.ChoiceRow("How Often", sessionType.Choices("frequency"), sessionType.Frequency(exercise.Id), value =>
            _ = sessionType.SaveAsync(profile => SessionTypeEditing.SetEntry(profile, "exerciseFrequencies", exercise.Id, value), failure)));
        group.Add(SettingRows.NumberRow("Always Include", "0 means no minimum", sessionType.ExactCount(exercise.Id), 0, 50, 1, value =>
            _ = sessionType.SaveAsync(profile => SessionTypeEditing.SetEntry(profile, "exactQuestionCounts", exercise.Id, value), failure)));
        group.SetMarginTop(6);
        group.SetMarginBottom(24);
        group.SetMarginStart(24);
        group.SetMarginEnd(24);

        var toolbar = Adw.ToolbarView.New();
        toolbar.AddTopBar(Adw.HeaderBar.New());
        toolbar.SetContent(group);

        var dialog = Adw.Dialog.New();
        dialog.SetTitle(exercise.Name);
        dialog.SetContentWidth(420);
        dialog.SetChild(toolbar);

        var closed = new TaskCompletionSource();
        dialog.OnClosed += (_, _) => closed.TrySetResult();
        dialog.Present(Navigator.Window);
        await closed.Task;
        row.SetSubtitle(Ui.Escape(SessionExerciseDetail(exercise, sessionType, sessionType.IsEnabled(exercise.Id))));
    }
}
