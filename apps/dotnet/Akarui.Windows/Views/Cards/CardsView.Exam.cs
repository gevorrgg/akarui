using Akarui.Shared;
using Akarui.Shared.Protocol;
using Akarui.Windows.Controls;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace Akarui.Windows.Views;

/// <summary>Exam setup belongs to Cards; the engine counts eligible questions for this specific selection.</summary>
public sealed partial class CardsView
{
    private readonly TextBlock lastExam = new() { FontSize = Ui.CaptionSize, TextWrapping = TextWrapping.Wrap };
    private Button examButton = null!;

    private SearchField searchField = null!;

    private Grid CreateHeader()
    {
        examButton = Ui.ToolButton(Glyphs.Edit, "Start Exam", async (_, _) => await OpenExamAsync());
        examButton.Height = 36;
        examButton.IsEnabled = false;
        ToolTipService.SetToolTip(examButton, "Start Exam");
        searchField = new SearchField("Search characters", "Meaning, reading or character", Theme) { Text = search };
        searchField.Changed += async text => await SearchSoonAsync(text);

        return PageHeader.Create("Cards", Theme, search: searchField, leading: examButton, leadingIcon: Glyphs.Edit);
    }

    public override void HandleKey(KeyRoutedEventArgs args)
    {
        if (stack.HandleKey(args))
        {
            return;
        }

        var control = Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Control);

        if (args.Key == VirtualKey.F && control.HasFlag(global::Windows.UI.Core.CoreVirtualKeyStates.Down))
        {
            if (collection is not null)
            {
                collection.FocusSearch();
            }
            else
            {
                searchField.FocusText();
            }
            args.Handled = true;
        }
    }

    private async Task OpenExamAsync()
    {
        if (!browser.CanStartExam || state is not BrowseState visible)
        {
            return;
        }

        var revision = browser.Revision;
        examButton.IsEnabled = false;
        try
        {
            var category = ExamCategory.From(visible);
            var options = await browser.GetOptionsAsync(category);

            if (revision != browser.Revision)
            {
                return;
            }

            if (!options.Modes.Any(mode => mode.Count > 0))
            {
                Navigator.ShowToast("No exam questions are available for these cards.");
                return;
            }

            var request = await ConfigureExamAsync(category, options);
            if (request is not null && revision == browser.Revision)
            {
                Navigator.StartSession(focus: new SessionFocus(Exam: request));
            }
        }
        catch (EngineException error)
        {
            await Navigator.ShowErrorAsync("The exam could not be prepared", error);
        }
        finally
        {
            if (revision == browser.Revision)
            {
                examButton.IsEnabled = true;
            }
        }
    }

    private async Task<ExamRequest?> ConfigureExamAsync(ExamCategory category, ExamOptions options)
    {
        var modes = options.Modes.Where(mode => mode.Count > 0).ToList();
        var modeLabels = modes.Select(mode => $"{mode.Label} · {mode.Count}").ToArray();
        var selectedMode = Math.Max(0, modes.FindIndex(mode => mode.Value == options.Mode));
        var counts = ExamOptions.Presets.ToList();
        var countLabels = counts.Select(count => count == 0 ? "All" : count.ToString()).Append("Custom").ToArray();
        var initialCount = counts.IndexOf(options.QuestionCount);
        var selectedCount = initialCount >= 0 ? initialCount : counts.Count;
        var modeMenu = new ComboBox { Header = "Mode", ItemsSource = modeLabels, SelectedIndex = selectedMode, HorizontalAlignment = HorizontalAlignment.Stretch };
        var countMenu = new ComboBox { Header = "Questions", ItemsSource = countLabels, SelectedIndex = selectedCount, HorizontalAlignment = HorizontalAlignment.Stretch };
        var custom = new TextBox { Header = "Custom count", Text = options.QuestionCount > 0 ? options.QuestionCount.ToString() : "" };
        var hint = Ui.Muted("", Theme);
        var dialog = new ContentDialog
        {
            Title = options.Category,
            Content = Ui.Column(12, modeMenu, countMenu, custom, hint),
            PrimaryButtonText = "Start Exam",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = Navigator.XamlRoot,
            RequestedTheme = Theme.ElementTheme,
        }.OpeningSmoothly(Theme.UsesAnimations);
        ExamRequest? request = null;

        void Refresh()
        {
            if (modeMenu.SelectedIndex < 0 || countMenu.SelectedIndex < 0)
            {
                dialog.IsPrimaryButtonEnabled = false;
                return;
            }

            var mode = modes[modeMenu.SelectedIndex];
            selectedCount = countMenu.SelectedIndex;
            custom.Visibility = selectedCount == counts.Count ? Visibility.Visible : Visibility.Collapsed;
            var number = selectedCount < counts.Count ? counts[selectedCount] :
                int.TryParse(custom.Text, out var typed) && typed > 0 ? typed : -1;
            request = options.Prepare(category, mode.Value, number);
            dialog.IsPrimaryButtonEnabled = request is not null;
            hint.Text = request is null ? $"Choose 1–{ExamOptions.MaximumQuestions:N0} questions or All." : "Exam results do not change your study progress.";
        }

        modeMenu.SelectionChanged += (_, _) => Refresh();
        countMenu.SelectionChanged += (_, _) => Refresh();
        custom.TextChanged += (_, _) => Refresh();
        Refresh();

        return await dialog.ShowAsync() == ContentDialogResult.Primary ? request : null;
    }
}
