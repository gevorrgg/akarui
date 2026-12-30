using System.Text.Json;
using Akarui.Linux.Controls;
using Akarui.Linux.Services;
using Akarui.Shared;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views;

/// <summary>
/// Settings, built from the engine's description of them, so that every setting shown is one the
/// engine knows, checks and applies. Data management belongs to Profile.
/// </summary>
/// <remarks>
/// This file builds the page and its sections; SettingsView.Controls builds the control of each
/// kind of setting.
/// </remarks>
public sealed partial class SettingsView(AppState app, INavigator navigator) : AppView(app, navigator)
{
    public override string Title => "Settings";

    /// <summary>Kept across rebuilds, so that changing the theme does not jump back to the top.</summary>
    private static double lastScrollOffset;

    private JsonElement values;

    public override bool HandleKey(uint key, Gdk.ModifierType modifiers)
    {
        if (!IsBackKey(key, modifiers)) return false;
        Navigator.ShowPageNamed("profile");
        return true;
    }

    public override async Task LoadAsync()
    {
        var sections = await LoadSettingsAsync();
        var column = Ui.Column(Theme.Gap * 2);

        // The settings of every session are on the Exercises page, as on the Mac.
        foreach (var section in sections.Where(section => !section.IsForLearning))
        {
            column.Append(CreateSection(section));
        }

        column.Append(CreateAboutSection());

        var page = Ui.Page(column, 760);
        var scrolling = page.GetVadjustment()!;
        scrolling.OnValueChanged += (_, _) => lastScrollOffset = scrolling.GetValue();
        var header = Navigator.CreateHeaderBar(Title);
        header.PackStart(Ui.IconButton(Ui.Icons.Back, "Back to Profile", () => Navigator.ShowPageNamed("profile")));
        SetContentWithoutHeader(WithHeader(header, page));
        GLib.Functions.IdleAdd(GLib.Constants.PRIORITY_DEFAULT_IDLE, () =>
        {
            scrolling.SetValue(lastScrollOffset);

            return false;
        });
    }

    /// <summary>One group of the settings every session uses, for the Exercises page.</summary>
    public Gtk.Widget CreateLearningSection(SettingsSection section, JsonElement currentValues)
    {
        values = currentValues;

        return CreateSection(section with { Title = "" });
    }

    private Adw.PreferencesGroup CreateSection(SettingsSection section)
    {
        var group = Adw.PreferencesGroup.New();
        group.SetTitle(Ui.Escape(section.Title));
        group.SetDescription(Ui.Escape(section.Explanation));

        foreach (var setting in section.Settings)
        {
            group.Add(CreateSettingRow(setting));
        }

        return group;
    }

    /// <summary>
    /// Asks the engine for the settings: keeps their current values for the controls, and returns
    /// the sections that describe them.
    /// </summary>
    private async Task<IReadOnlyList<SettingsSection>> LoadSettingsAsync()
    {
        var state = await App.Engine.SendAsync<SettingsForm>("settings");
        values = state.Values;

        return state.Sections;
    }

    /// <summary>The setting's current value, as the engine last reported it.</summary>
    private JsonElement ReadValue(SettingDescription setting)
    {
        return values.GetProperty(setting.Group).GetProperty(setting.Key);
    }

    private Gtk.Widget CreateSettingRow(SettingDescription setting)
    {
        return setting.Control.Type switch
        {
            "toggle" => CreateToggle(setting),
            "choice" => CreateChoice(setting),
            "multiple-choice" => CreateMultipleChoice(setting),
            "slider" => CreateSlider(setting),
            "voice" => CreateVoiceChoice(setting),
            "palette" => CreatePaletteChoice(setting),
            _ => CreateActionRow(setting, Ui.Muted($"Unknown control {setting.Control.Type}")),
        };
    }

    private static Adw.ActionRow CreateActionRow(SettingDescription setting, Gtk.Widget? suffix)
    {
        var row = Adw.ActionRow.New();
        row.SetTitle(Ui.Escape(setting.Title));
        row.SetSubtitle(Ui.Escape(setting.Description));

        if (suffix is not null)
        {
            suffix.SetValign(Gtk.Align.Center);
            row.AddSuffix(suffix);
        }

        return row;
    }

    private async Task ChangeAsync(SettingDescription setting, object value)
    {
        try
        {
            await App.ChangeSettingAsync(setting.Group, setting.Key, value);
            await LoadSettingsAsync();
        }
        catch (EngineException error)
        {
            await Navigator.ShowErrorAsync("This setting could not be changed", error);
        }
    }

    // About

    private static Gtk.Box CreateAboutSection()
    {
        var column = Ui.Column(6, Ui.Heading("About"));
        column.Append(Ui.Muted("Akarui 3.8.0 for Linux. Kanji data: KANJIDIC2 and JMdict (EDRDG, CC BY-SA 4.0), stroke order: KanjiVG (Ulrich Apel, CC BY-SA 3.0), components: KRADFILE (CC BY-SA 4.0), example sentences: Tatoeba and the Tanaka Corpus (CC BY), font: Klee One (Fontworks, SIL OFL 1.1). Reading texts: each with its source and licence, shown under the text. Natural voices: VOICEVOX:四国めたん and VOICEVOX:青山龍星, with pitch accents from Kanjium (CC BY-SA 4.0), decoded with Concentus (BSD); other speech: Open JTalk (BSD) or eSpeak NG (GPL), when installed.", "caption-text"));
        column.Append(Ui.Muted("Keys while studying: Enter continues · Esc ends the session · 1–9 choose an answer · 1–4 choose a rating · Space turns a card.", "caption-text"));

        return column;
    }
}
