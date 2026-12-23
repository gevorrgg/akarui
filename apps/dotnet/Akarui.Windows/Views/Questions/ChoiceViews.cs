using System.Diagnostics;
using Akarui.Shared;
using Akarui.Shared.Protocol;
using Akarui.Windows.Controls;
using Akarui.Windows.Services;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace Akarui.Windows.Views.Questions;

public enum OptionState
{
    Open,
    Chosen,
    Right,
    Wrong,
    Dimmed,
}

/// <summary>One answer to choose. After the answer it shows whether it was the right one.</summary>
public sealed class OptionButton : Button
{
    private readonly AnswerOption option;
    private readonly Theme theme;
    private readonly TextBlock? explanation;

    public OptionButton(AnswerOption option, Theme theme, int number)
    {
        this.option = option;
        this.theme = theme;

        var isJapanese = option.Style != "text";
        var size = ChooseFontSize(option.Style);
        var label = isJapanese ? Ui.Japanese(option.Label, theme, size) : Ui.Text(option.Label, theme, size);
        label.HorizontalAlignment = HorizontalAlignment.Center;
        label.TextAlignment = TextAlignment.Center;

        var content = Ui.Column(2, label);

        if (!string.IsNullOrEmpty(option.Explanation))
        {
            explanation = Ui.Muted(option.Explanation, theme, Ui.CaptionSize);
            explanation.HorizontalAlignment = HorizontalAlignment.Center;
            explanation.TextAlignment = TextAlignment.Center;
            explanation.Visibility = Visibility.Collapsed;
            content.Children.Add(explanation);
        }

        Content = content;
        HorizontalAlignment = HorizontalAlignment.Stretch;
        HorizontalContentAlignment = HorizontalAlignment.Center;
        MinHeight = option.Style == "character" ? 96 : theme.RowHeight + 6;
        MinWidth = option.Style == "character" ? 96 : 0;
        Padding = new Thickness(16, 10, 16, 10);
        CornerRadius = new CornerRadius(Theme.OptionRadius);
        BorderThickness = new Thickness(2);
        AutomationProperties.SetName(this, $"{number}. {option.Label}");
        ToolTipService.SetToolTip(this, $"Key {number}");
        Show(OptionState.Open);
    }

    public string Value => option.Value;

    private static double ChooseFontSize(string style)
    {
        return style switch
        {
            "character" => 48,
            "word" => 26,
            "kana" => 26,
            _ => Ui.BodyLargeSize,
        };
    }

    public void Show(OptionState state)
    {
        var isAnswered = state is OptionState.Right or OptionState.Wrong or OptionState.Dimmed;
        var (background, border) = DescribeColors(state);
        Background = new SolidColorBrush(background);
        BorderBrush = new SolidColorBrush(border);
        Opacity = state == OptionState.Dimmed ? 0.55 : 1;
        IsHitTestVisible = !isAnswered;
        IsTabStop = !isAnswered;

        if (explanation is not null)
        {
            explanation.Visibility = isAnswered ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    private (Color Background, Color Border) DescribeColors(OptionState state)
    {
        return state switch
        {
            OptionState.Chosen => (theme.AccentSoft, theme.Accent),
            OptionState.Right => (theme.GoodSoft, theme.Good),
            OptionState.Wrong => (theme.MissedSoft, theme.Missed),
            _ => (theme.Surface, theme.Ghost),
        };
    }
}

/// <summary>Arranges options: big characters in a grid, short answers in two columns, long ones in one.</summary>
public static class OptionLayout
{
    public static Panel Arrange(IReadOnlyList<OptionButton> buttons, IReadOnlyList<AnswerOption> options, bool usesGrid)
    {
        var usesCharacters = options.All(option => option.Style == "character");

        if (usesGrid || usesCharacters)
        {
            var grid = new WrapPanel { Spacing = 10, CentersLines = true };

            foreach (var button in buttons)
            {
                grid.Children.Add(button);
            }

            return grid;
        }

        var isShort = options.All(option => option.Label.Length <= 14);
        var columnCount = isShort ? 2 : 1;

        return CreateColumns(buttons, columnCount);
    }

    private static Grid CreateColumns(IReadOnlyList<OptionButton> buttons, int columnCount)
    {
        var grid = new Grid { ColumnSpacing = 10, RowSpacing = 10 };

        for (var column = 0; column < columnCount; column++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        }

        var rowCount = (int)Math.Ceiling(buttons.Count / (double)columnCount);

        for (var row = 0; row < rowCount; row++)
        {
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        }

        for (var index = 0; index < buttons.Count; index++)
        {
            Grid.SetRow(buttons[index], index / columnCount);
            Grid.SetColumn(buttons[index], index % columnCount);
            grid.Children.Add(buttons[index]);
        }

        return grid;
    }
}

/// <summary>A thin bar that empties while the time for a timed question runs out.</summary>
public sealed class TimeBar : UserControl
{
    private readonly ProgressBar bar = new() { Minimum = 0, Maximum = 1, Value = 1, Height = 4 };
    private readonly DispatcherQueueTimer timer;
    private readonly Stopwatch elapsed = new();
    private readonly double totalSeconds;

    public TimeBar(int seconds, Theme theme, Func<Task> onTimeOut)
    {
        totalSeconds = seconds;
        bar.Foreground = new SolidColorBrush(theme.Accent);
        AutomationProperties.SetName(bar, $"{seconds} seconds");
        Content = bar;

        timer = DispatcherQueue.GetForCurrentThread().CreateTimer();
        timer.Interval = TimeSpan.FromMilliseconds(50);
        timer.Tick += async (_, _) =>
        {
            var share = 1 - (elapsed.Elapsed.TotalSeconds / totalSeconds);
            bar.Value = Math.Max(0, share);

            if (share <= 0)
            {
                Stop();
                await onTimeOut();
            }
        };

        elapsed.Start();
        timer.Start();
    }

    public void Stop()
    {
        timer.Stop();
        elapsed.Stop();
    }
}

public sealed class ChoiceView : QuestionView
{
    private readonly ChoiceQuestion question;
    private readonly List<OptionButton> buttons = [];
    private readonly StackPanel promptArea;
    private readonly TimeBar? timeBar;
    private string? givenAnswer;

    public ChoiceView(QuestionContext context) : base(context)
    {
        question = (ChoiceQuestion)context.Question;
        promptArea = PromptView.Create(question.Prompt, context);

        var number = 1;

        foreach (var option in question.Options)
        {
            var button = new OptionButton(option, Theme, number);
            button.Click += async (_, _) => await ChooseAsync(button.Value);
            buttons.Add(button);
            number++;
        }

        var column = Ui.Column(Theme.Gap * 1.5, promptArea);

        if (question.TimeLimitSeconds is int seconds)
        {
            timeBar = new TimeBar(seconds, Theme, async () => await SubmitAsync(Answers.Choice(null)));
            column.Children.Add(timeBar);
        }

        column.Children.Add(OptionLayout.Arrange(buttons, question.Options, question.Layout == "grid"));
        Content = column;
    }

    private async Task ChooseAsync(string value)
    {
        if (IsAnswered)
        {
            return;
        }

        givenAnswer = value;
        await SubmitAsync(Answers.Choice(value));
    }

    public override void ShowResult(Feedback feedback)
    {
        foreach (var button in buttons)
        {
            var isSolution = button.Value == question.Solution;
            var isGivenAnswer = button.Value == givenAnswer;
            var state = OptionState.Dimmed;

            if (isSolution)
            {
                state = OptionState.Right;
            }
            else if (isGivenAnswer)
            {
                state = OptionState.Wrong;
            }

            button.Show(state);
        }

        if (question.RevealedPrompt is Prompt revealedPrompt)
        {
            var revealed = PromptView.Create(revealedPrompt, Context);
            promptArea.Children.Clear();
            promptArea.Children.Add(revealed);
        }
    }

    public override void Stop() => timeBar?.Stop();

    public override void HandleKey(KeyRoutedEventArgs args)
    {
        var index = ReadNumberKey(args);
        var isOption = index is int optionIndex && optionIndex < buttons.Count;

        if (isOption && !IsAnswered)
        {
            args.Handled = true;
            _ = ChooseAsync(buttons[index!.Value].Value);
        }
    }
}

/// <summary>Choose every option that fits, then check.</summary>
public sealed class SelectionView : QuestionView
{
    private readonly SelectionQuestion question;
    private readonly List<OptionButton> buttons = [];
    private readonly HashSet<string> selected = [];
    private readonly Button checkButton;

    public SelectionView(QuestionContext context) : base(context)
    {
        question = (SelectionQuestion)context.Question;

        var number = 1;

        foreach (var option in question.Options)
        {
            var button = new OptionButton(option, Theme, number);
            button.Click += (_, _) => Toggle(button.Value);
            buttons.Add(button);
            number++;
        }

        checkButton = Ui.PrimaryButton("Check", async (_, _) => await SubmitAsync(Answers.Selection(selected)));
        checkButton.HorizontalAlignment = HorizontalAlignment.Stretch;
        checkButton.IsEnabled = false;

        Content = Ui.Column(
            Theme.Gap * 1.5,
            PromptView.Create(question.Prompt, context),
            OptionLayout.Arrange(buttons, question.Options, usesGrid: true),
            checkButton);
    }

    private void Toggle(string value)
    {
        if (IsAnswered)
        {
            return;
        }

        var wasSelected = selected.Remove(value);

        if (!wasSelected)
        {
            selected.Add(value);
        }

        foreach (var button in buttons)
        {
            var isSelected = selected.Contains(button.Value);
            button.Show(isSelected ? OptionState.Chosen : OptionState.Open);
        }

        checkButton.IsEnabled = selected.Count > 0;
    }

    public override void ShowResult(Feedback feedback)
    {
        checkButton.Visibility = Visibility.Collapsed;

        foreach (var button in buttons)
        {
            var isSolution = question.Solutions.Contains(button.Value);
            var isSelected = selected.Contains(button.Value);
            var state = OptionState.Dimmed;

            if (isSolution)
            {
                state = OptionState.Right;
            }
            else if (isSelected)
            {
                state = OptionState.Wrong;
            }

            button.Show(state);
        }
    }

    public override void HandleKey(KeyRoutedEventArgs args)
    {
        var index = ReadNumberKey(args);
        var isOption = index is int optionIndex && optionIndex < buttons.Count;

        if (isOption && !IsAnswered)
        {
            args.Handled = true;
            Toggle(buttons[index!.Value].Value);
        }
    }
}
