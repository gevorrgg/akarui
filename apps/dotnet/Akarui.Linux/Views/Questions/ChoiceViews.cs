using System.Diagnostics;
using Akarui.Linux.Controls;
using Akarui.Linux.Services;
using Akarui.Shared;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views.Questions;

public enum OptionState
{
    Open,
    Chosen,
    Right,
    Wrong,
    Dimmed,
}

/// <summary>One answer to choose. After the answer it shows whether it was the right one.</summary>
public sealed class OptionButton
{
    private readonly AnswerOption option;
    private readonly Gtk.Label? explanation;
    private string stateClass = "";

    public OptionButton(AnswerOption option, Theme theme, int number)
    {
        this.option = option;

        var isJapanese = option.Style != "text";
        var size = ChooseFontSize(option.Style);
        var label = isJapanese ? Ui.Japanese(option.Label, theme, size) : Ui.Text(option.Label, "body-large");
        Ui.Centered(label);

        var content = Ui.Column(2, label);

        if (!string.IsNullOrEmpty(option.Explanation))
        {
            explanation = Ui.Centered(Ui.Muted(option.Explanation, "caption-text"));
            explanation.SetVisible(false);
            content.Append(explanation);
        }

        Button = Gtk.Button.New();
        Button.SetChild(content);
        Button.AddCssClass("option");
        Button.SetTooltipText($"Key {number}");
        Button.SetHexpand(true);

        var isCharacter = option.Style == "character";
        var minimumSize = isCharacter ? 96 : 52;
        Button.SetSizeRequest(isCharacter ? 96 : -1, minimumSize);
        Show(OptionState.Open);
    }

    public Gtk.Button Button { get; }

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

        if (stateClass != "")
        {
            Button.RemoveCssClass(stateClass);
        }

        stateClass = state switch
        {
            OptionState.Chosen => "chosen",
            OptionState.Right => "right",
            OptionState.Wrong => "wrong",
            OptionState.Dimmed => "dimmed",
            _ => "",
        };

        if (stateClass != "")
        {
            Button.AddCssClass(stateClass);
        }

        // Answered options keep their colours but no longer react.
        Button.SetCanTarget(!isAnswered);
        Button.SetFocusable(!isAnswered);
        explanation?.SetVisible(isAnswered);
    }
}

/// <summary>Arranges options: big characters in a grid, short answers in two columns, long ones in one.</summary>
public static class OptionLayout
{
    public static Gtk.Widget Arrange(IReadOnlyList<OptionButton> buttons, IReadOnlyList<AnswerOption> options, bool usesGrid)
    {
        var usesCharacters = options.All(option => option.Style == "character");

        if (usesGrid || usesCharacters)
        {
            var flow = Ui.WrappingRow(10, centersLines: true);

            foreach (var button in buttons)
            {
                button.Button.SetHexpand(false);
                flow.Append(button.Button);
            }

            return flow;
        }

        var isShort = options.All(option => option.Label.Length <= 14);
        var columnCount = isShort ? 2 : 1;

        return CreateColumns(buttons, columnCount);
    }

    private static Gtk.Grid CreateColumns(IReadOnlyList<OptionButton> buttons, int columnCount)
    {
        var grid = Gtk.Grid.New();
        grid.SetColumnSpacing(10);
        grid.SetRowSpacing(10);
        grid.SetColumnHomogeneous(true);

        for (var index = 0; index < buttons.Count; index++)
        {
            var row = index / columnCount;
            var column = index % columnCount;
            grid.Attach(buttons[index].Button, column, row, 1, 1);
        }

        return grid;
    }
}

/// <summary>A thin bar that empties while the time for a timed question runs out.</summary>
public sealed class TimeBar
{
    private readonly Stopwatch elapsed = Stopwatch.StartNew();
    private readonly double totalSeconds;
    private readonly Func<Task> onTimeOut;
    private bool isRunning = true;

    public TimeBar(int seconds, Func<Task> onTimeOut)
    {
        totalSeconds = seconds;
        this.onTimeOut = onTimeOut;
        Bar = Gtk.ProgressBar.New();
        Bar.AddCssClass("progress-track");
        Bar.SetFraction(1);
        Bar.SetTooltipText($"{seconds} seconds");
        _ = RunAsync();
    }

    public Gtk.ProgressBar Bar { get; }

    private async Task RunAsync()
    {
        while (isRunning)
        {
            var share = 1 - (elapsed.Elapsed.TotalSeconds / totalSeconds);
            Bar.SetFraction(Math.Max(0, share));

            if (share <= 0)
            {
                Stop();
                await onTimeOut();

                return;
            }

            await Task.Delay(50);
        }
    }

    public void Stop()
    {
        isRunning = false;
        elapsed.Stop();
    }
}

public sealed class ChoiceView : QuestionView
{
    private readonly ChoiceQuestion question;
    private readonly List<OptionButton> buttons = [];
    private readonly Gtk.Box promptArea;
    private readonly TimeBar? timeBar;
    private string? givenAnswer;

    public ChoiceView(QuestionContext context) : base(context)
    {
        question = (ChoiceQuestion)context.Question;
        promptArea = Ui.Column(0, PromptView.Create(question.Prompt, context));
        promptArea.SetHalign(Gtk.Align.Center);

        var number = 1;

        foreach (var option in question.Options)
        {
            var button = new OptionButton(option, Theme, number);
            button.Button.OnClicked += async (_, _) => await ChooseAsync(button.Value);
            buttons.Add(button);
            number++;
        }

        Widget.SetSpacing((int)(Theme.Gap * 1.5));
        Widget.Append(promptArea);

        if (question.TimeLimitSeconds is int seconds)
        {
            timeBar = new TimeBar(seconds, async () => await SubmitAsync(Answers.Choice(null)));
            Widget.Append(timeBar.Bar);
        }

        Widget.Append(OptionLayout.Arrange(buttons, question.Options, question.Layout == "grid"));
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
            Ui.RemoveAllChildren(promptArea);
            promptArea.Append(PromptView.Create(revealedPrompt, Context));
        }
    }

    public override void Stop() => timeBar?.Stop();

    public override bool HandleKey(uint key)
    {
        var index = ReadNumberKey(key);
        var isOption = index is int optionIndex && optionIndex < buttons.Count;

        if (isOption && !IsAnswered)
        {
            _ = ChooseAsync(buttons[index!.Value].Value);

            return true;
        }

        return false;
    }
}

/// <summary>Choose every option that fits, then check.</summary>
public sealed class SelectionView : QuestionView
{
    private readonly SelectionQuestion question;
    private readonly List<OptionButton> buttons = [];
    private readonly HashSet<string> selected = [];
    private readonly Gtk.Button checkButton;

    public SelectionView(QuestionContext context) : base(context)
    {
        question = (SelectionQuestion)context.Question;

        var number = 1;

        foreach (var option in question.Options)
        {
            var button = new OptionButton(option, Theme, number);
            button.Button.OnClicked += (_, _) => Toggle(button.Value);
            buttons.Add(button);
            number++;
        }

        checkButton = Ui.PrimaryButton("Check", async () => await SubmitAsync(Answers.Selection(selected)));
        checkButton.SetSensitive(false);

        Widget.SetSpacing((int)(Theme.Gap * 1.5));
        Widget.Append(PromptView.Create(question.Prompt, context));
        Widget.Append(OptionLayout.Arrange(buttons, question.Options, usesGrid: true));
        Widget.Append(checkButton);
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

        checkButton.SetSensitive(selected.Count > 0);
    }

    public override void ShowResult(Feedback feedback)
    {
        checkButton.SetVisible(false);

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

    public override bool HandleKey(uint key)
    {
        var index = ReadNumberKey(key);
        var isOption = index is int optionIndex && optionIndex < buttons.Count;

        if (isOption && !IsAnswered)
        {
            Toggle(buttons[index!.Value].Value);

            return true;
        }

        return false;
    }
}
