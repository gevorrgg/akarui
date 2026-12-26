using System.Text.Json;
using Akarui.Shared;
using Akarui.Shared.Protocol;
using Akarui.Windows.Controls;
using Akarui.Windows.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Akarui.Windows.Views;

/// <summary>
/// Settings, built from the engine's description of them, so that every setting shown is one the
/// engine knows, checks and applies. Below them: backup, synchronisation and erasing progress.
/// </summary>
/// <remarks>
/// This file builds the page and its sections; SettingsView.Controls builds the control of each
/// kind of setting, and SettingsView.YourData the backup, sync and erase rows.
/// </remarks>
public sealed partial class SettingsView(AppState app, INavigator navigator) : AppView(app, navigator)
{
    /// <summary>Kept across rebuilds, so that changing the theme does not jump back to the top.</summary>
    private static double lastScrollOffset;

    private JsonElement values;
    private ScrollViewer? page;

    public override async Task LoadAsync()
    {
        var sections = await LoadSettingsAsync();
        var column = Ui.Column(Theme.Gap * 2);

        // Learning settings live on the Exercises page, as on the Mac.
        foreach (var section in sections.Where(section => !section.IsForLearning))
        {
            column.Children.Add(CreateSection(section));
        }

        column.Children.Add(CreateDataSection());
        column.Children.Add(CreateAboutSection());

        page = CreatePage(column, 760);
        page.ViewChanged += (_, _) => lastScrollOffset = page.VerticalOffset;
        page.Loaded += (_, _) => page.ChangeView(null, lastScrollOffset, null, disableAnimation: true);
        Content = page;
    }

    /// <summary>One learning section, without its title, for the Exercises page.</summary>
    public async Task<UIElement> CreateLearningSectionAsync(string sectionId)
    {
        var sections = await LoadSettingsAsync();
        var section = sections.First(section => section.Id == sectionId);

        return CreateSection(section with { Title = "" });
    }

    private StackPanel CreateSection(SettingsSection section)
    {
        var column = Ui.Column(4);

        if (section.Title != "")
        {
            column.Children.Add(Ui.Heading(section.Title, Theme));
        }

        if (section.Explanation != "")
        {
            var explanation = Ui.Muted(section.Explanation, Theme);
            explanation.Margin = new Thickness(0, 0, 0, 8);
            column.Children.Add(explanation);
        }

        foreach (var setting in section.Settings)
        {
            column.Children.Add(CreateSettingRow(setting));
        }

        return column;
    }

    /// <summary>
    /// Asks the engine for the settings: keeps their current values for the controls, and returns
    /// the sections that describe them.
    /// </summary>
    private async Task<List<SettingsSection>> LoadSettingsAsync()
    {
        var state = await App.Engine.SendAsync("settings");
        values = state.GetProperty("values");

        return state.GetProperty("sections").Deserialize<List<SettingsSection>>(AkaruiJson.Options)!;
    }

    /// <summary>The setting's current value, as the engine last reported it.</summary>
    private JsonElement ReadValue(SettingDescription setting)
    {
        return values.GetProperty(setting.Group).GetProperty(setting.Key);
    }

    /// <summary>The title and description on the left, the control on the right (or below, if wide).</summary>
    private Grid CreateSettingRow(SettingDescription setting)
    {
        var control = CreateControl(setting);
        var isWide = setting.Control.Type is "multiple-choice" or "palette";
        var row = new Grid { ColumnSpacing = 16, RowSpacing = 8, MinHeight = Theme.RowHeight, Padding = new Thickness(0, 6, 0, 6) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        row.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var label = Ui.Column(0, Ui.Text(setting.Title, Theme));

        if (setting.Description != "")
        {
            label.Children.Add(Ui.Muted(setting.Description, Theme, Ui.CaptionSize));
        }

        label.VerticalAlignment = VerticalAlignment.Center;
        AutomationProperties.SetName(control, setting.Title);

        if (isWide)
        {
            Grid.SetRow(control, 1);
            Grid.SetColumnSpan(control, 2);
        }
        else
        {
            Grid.SetColumn(control, 1);
            control.VerticalAlignment = VerticalAlignment.Center;
        }

        row.Children.Add(label);
        row.Children.Add(control);

        return row;
    }

    private FrameworkElement CreateControl(SettingDescription setting)
    {
        return setting.Control.Type switch
        {
            "toggle" => CreateToggle(setting),
            "choice" => CreateChoice(setting),
            "multiple-choice" => CreateMultipleChoice(setting),
            "slider" => CreateSlider(setting),
            "voice" => CreateVoiceChoice(setting),
            "palette" => CreatePaletteChoice(setting),
            _ => Ui.Muted($"Unknown control {setting.Control.Type}", Theme),
        };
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

    private StackPanel CreateAboutSection()
    {
        var column = Ui.Column(6, Ui.Heading("About", Theme));
        column.Children.Add(Ui.Muted("Akarui 3.0 for Windows. Kanji data: KANJIDIC2 and JMdict (EDRDG, CC BY-SA 4.0), stroke order: KanjiVG (Ulrich Apel, CC BY-SA 3.0), components: KRADFILE (CC BY-SA 4.0), example sentences: Tatoeba and the Tanaka Corpus (CC BY), font: Klee One (Fontworks, SIL OFL 1.1). Reading texts: each with its source and licence, shown under the text. Natural voices: VOICEVOX:四国めたん and VOICEVOX:青山龍星, with pitch accents from Kanjium (CC BY-SA 4.0), decoded with Concentus (BSD); other speech: the voices of Windows.", Theme, Ui.CaptionSize));
        column.Children.Add(Ui.Muted("Keys while studying: Enter continues · Esc ends the session · 1–9 choose an answer · 1–4 choose a rating · Space turns a card.", Theme, Ui.CaptionSize));

        return column;
    }
}
