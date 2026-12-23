using System.Text.Json;
using Akarui.Shared;
using Akarui.Shared.Protocol;
using Akarui.Windows.Controls;
using Akarui.Windows.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.System;
using ShapePath = Microsoft.UI.Xaml.Shapes.Path;

namespace Akarui.Windows.Views.Questions;

internal static class RowNames
{
    public static string Of(string row)
    {
        return row switch
        {
            "meaning" => "Meaning",
            "on" => "On’yomi",
            "kun" => "Kun’yomi",
            _ => row,
        };
    }
}

/// <summary>Recall the card, turn it over, and say honestly which rows were remembered.</summary>
public sealed class CardRecallView : QuestionView
{
    private readonly CardRecallQuestion question;
    private readonly HashSet<string> rememberedRows;
    private bool isTurned;

    public CardRecallView(QuestionContext context) : base(context)
    {
        question = (CardRecallQuestion)context.Question;
        rememberedRows = [.. question.Rows];
        ShowFront();
    }

    private void ShowFront()
    {
        var turnButton = Ui.PrimaryButton("Turn the card", (_, _) => ShowBack());
        turnButton.HorizontalAlignment = HorizontalAlignment.Stretch;
        ToolTipService.SetToolTip(turnButton, "Turn the card (Space)");
        Content = Ui.Column(Theme.Gap * 1.5, PromptView.BigCharacter(question.Symbol, Theme), turnButton);
        Loaded += (_, _) => turnButton.Focus(FocusState.Programmatic);
    }

    private void ShowBack()
    {
        isTurned = true;
        var column = Ui.Column(Theme.Gap * 1.5, CreateCard());

        var hint = Ui.Muted("Leave selected what you remembered.", Theme);
        hint.HorizontalAlignment = HorizontalAlignment.Center;
        column.Children.Add(hint);

        var chips = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Center };

        foreach (var row in question.Rows)
        {
            var chip = new ToggleButton
            {
                Content = RowNames.Of(row),
                IsChecked = true,
                CornerRadius = new CornerRadius(Theme.OptionRadius),
                Padding = new Thickness(16, 7, 16, 8),
            };

            chip.Click += (_, _) => ToggleRow(row, chip.IsChecked == true);
            chips.Children.Add(chip);
        }

        column.Children.Add(chips);

        var doneButton = Ui.PrimaryButton("Done", async (_, _) => await SubmitRememberedRowsAsync());
        doneButton.HorizontalAlignment = HorizontalAlignment.Stretch;
        column.Children.Add(doneButton);
        Content = column;
        doneButton.Focus(FocusState.Programmatic);
    }

    private UIElement CreateCard()
    {
        var card = Context.FindCard(question.Symbol);

        return card is null ? PromptView.BigCharacter(question.Symbol, Theme) : CharacterCardView.Create(card, App);
    }

    private void ToggleRow(string row, bool isRemembered)
    {
        if (isRemembered)
        {
            rememberedRows.Add(row);
        }
        else
        {
            rememberedRows.Remove(row);
        }
    }

    private async Task SubmitRememberedRowsAsync()
    {
        var answer = question.Rows.ToDictionary(row => row, rememberedRows.Contains);
        await SubmitAsync(Answers.CardRecall(answer));
    }

    public override void ShowResult(Feedback feedback)
    {
        Content = CreateCard();
    }

    public override void HandleKey(KeyRoutedEventArgs args)
    {
        var isSpace = args.Key == VirtualKey.Space;

        if (isSpace && !isTurned && !IsAnswered)
        {
            args.Handled = true;
            ShowBack();
        }
    }
}

/// <summary>One row of the card may be wrong. Which one, or is everything right?</summary>
public sealed class ProofreadingView : QuestionView
{
    private const string NothingIsWrong = "none";

    private readonly ProofreadingQuestion question;
    private readonly Dictionary<string, Button> buttonsByRow = [];
    private string? givenAnswer;

    public ProofreadingView(QuestionContext context) : base(context)
    {
        question = (ProofreadingQuestion)context.Question;
        var column = Ui.Column(10, PromptView.BigCharacter(question.Symbol, Theme));
        var number = 1;

        foreach (var row in question.Rows)
        {
            var button = CreateRowButton(row, number);
            buttonsByRow[row.Row] = button;
            column.Children.Add(button);
            number++;
        }

        var nothingWrongButton = CreateButton(Ui.Text("Everything is right", Theme, Ui.BodyLargeSize), NothingIsWrong, number);
        buttonsByRow[NothingIsWrong] = nothingWrongButton;
        column.Children.Add(nothingWrongButton);
        Content = column;
    }

    private Button CreateRowButton(ProofreadingRow row, int number)
    {
        var label = Ui.Muted(RowNames.Of(row.Row), Theme, Ui.CaptionSize);
        var isMeaning = row.Row == "meaning";
        var text = isMeaning ? Ui.Text(row.Text, Theme, Ui.BodyLargeSize) : Ui.Japanese(row.Text, Theme, Ui.TitleSize);
        var content = Ui.Column(2, label, text);

        return CreateButton(content, row.Row, number);
    }

    private Button CreateButton(UIElement content, string value, int number)
    {
        var button = new Button
        {
            Content = content,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            Padding = new Thickness(18, 10, 18, 10),
            MinHeight = Theme.RowHeight + 6,
            CornerRadius = new CornerRadius(Theme.OptionRadius),
            BorderThickness = new Thickness(2),
            BorderBrush = new SolidColorBrush(Theme.Ghost),
            Background = new SolidColorBrush(Theme.Surface),
            Tag = value,
        };

        ToolTipService.SetToolTip(button, $"Key {number}");
        button.Click += async (_, _) => await ChooseAsync(value);

        return button;
    }

    private async Task ChooseAsync(string value)
    {
        if (IsAnswered)
        {
            return;
        }

        givenAnswer = value;
        await SubmitAsync(Answers.Proofreading(value));
    }

    public override void ShowResult(Feedback feedback)
    {
        var solution = question.FalseRow ?? NothingIsWrong;

        foreach (var (value, button) in buttonsByRow)
        {
            var isSolution = value == solution;
            var isGivenAnswer = value == givenAnswer;
            button.IsHitTestVisible = false;

            if (isSolution)
            {
                button.Background = new SolidColorBrush(Theme.GoodSoft);
                button.BorderBrush = new SolidColorBrush(Theme.Good);
            }
            else if (isGivenAnswer)
            {
                button.Background = new SolidColorBrush(Theme.MissedSoft);
                button.BorderBrush = new SolidColorBrush(Theme.Missed);
            }
            else
            {
                button.Opacity = 0.55;
            }

            var isWrongRow = value == question.FalseRow;

            if (isWrongRow && button.Content is StackPanel content)
            {
                content.Children.Add(Ui.Muted($"Should be {question.CorrectText}", Theme, Ui.CaptionSize));
            }
        }
    }

    public override void HandleKey(KeyRoutedEventArgs args)
    {
        var index = ReadNumberKey(args);
        var values = buttonsByRow.Keys.ToList();
        var isOption = index is int optionIndex && optionIndex < values.Count;

        if (isOption && !IsAnswered)
        {
            args.Handled = true;
            _ = ChooseAsync(values[index!.Value]);
        }
    }
}

/// <summary>Write the kanji. A study phase may come first, in which the model is shown.</summary>
public sealed class DrawingView : QuestionView
{
    private readonly DrawingQuestion question;
    private readonly ContentControl padArea = new() { HorizontalContentAlignment = HorizontalAlignment.Stretch };
    private DrawingPad? pad;
    private CancellationTokenSource? studyTime;

    public DrawingView(QuestionContext context) : base(context)
    {
        question = (DrawingQuestion)context.Question;
        Content = Ui.Column(Theme.Gap, PromptView.Create(question.Prompt, context), padArea);
        Loaded += async (_, _) => await BeginAsync();
    }

    private async Task BeginAsync()
    {
        if (question.StudyMilliseconds is int studyMilliseconds)
        {
            ShowModelForStudy();
            studyTime = new CancellationTokenSource();

            try
            {
                await Task.Delay(studyMilliseconds, studyTime.Token);
            }
            catch (TaskCanceledException)
            {
                // The learner covered it sooner.
            }
        }

        if (!IsAnswered)
        {
            await ShowPadAsync();
        }
    }

    private void ShowModelForStudy()
    {
        var strokes = Context.FindStrokes(question.Symbol);
        var canvas = new StrokeCanvas(Theme, Theme.CanvasSize) { HorizontalAlignment = HorizontalAlignment.Center };
        var paths = new List<ShapePath>();
        var lengths = new List<double>();

        if (strokes is not null)
        {
            canvas.AddGrid();

            for (var index = 0; index < strokes.Paths.Count; index++)
            {
                paths.Add(canvas.AddStroke(strokes.Paths[index], Theme.Ink));
                lengths.Add(StrokeCanvas.MeasureLength(strokes.Points[index]));
            }
        }

        var coverButton = Ui.QuietButton("Cover it now", (_, _) => studyTime?.Cancel());
        coverButton.HorizontalAlignment = HorizontalAlignment.Center;
        padArea.Content = Ui.Column(10, canvas, coverButton);
        _ = StrokeCanvas.AnimateStrokesAsync(paths, lengths, Theme.UsesAnimations, CancellationToken.None);
    }

    private async Task ShowPadAsync()
    {
        var drawing = await App.Engine.SendAsync<DrawingState>("drawing.start");
        pad = new DrawingPad(App, drawing, isLocked: false, onFinished: SubmitDrawingAsync);
        padArea.Content = pad;
    }

    private async Task SubmitDrawingAsync(JsonElement judgedDrawing)
    {
        await SubmitAsync(Answers.Drawing(judgedDrawing));
    }

    public override void Stop() => studyTime?.Cancel();

    public override void ShowResult(Feedback feedback)
    {
        if (pad is null)
        {
            studyTime?.Cancel();

            return;
        }

        pad.Lock();
    }
}

/// <summary>The kanji is drawn with one stroke out of order. Which one?</summary>
public sealed class StrokeOrderView : QuestionView
{
    private readonly StrokeOrderQuestion question;
    private readonly StrokePresentation? strokes;
    private readonly StrokeCanvas canvas;
    private readonly List<ShapePath> strokePaths = [];
    private readonly List<ShapePath> tapTargets = [];
    private readonly Button replayButton;
    private CancellationTokenSource? animation;

    public StrokeOrderView(QuestionContext context) : base(context)
    {
        question = (StrokeOrderQuestion)context.Question;
        strokes = context.FindStrokes(question.Symbol);
        canvas = new StrokeCanvas(Theme, Theme.CanvasSize) { HorizontalAlignment = HorizontalAlignment.Center };
        AutomationProperties.SetName(canvas, "Tap the stroke that is out of order");
        canvas.AddGrid();

        if (strokes is not null)
        {
            AddStrokes(strokes);
        }

        var surface = Ui.Surface(canvas, Theme.Surface, Theme.OptionRadius, 0);
        surface.HorizontalAlignment = HorizontalAlignment.Center;

        replayButton = Ui.ToolButton(Glyphs.Play, "Play again", (_, _) => _ = PlayAsync());
        replayButton.HorizontalAlignment = HorizontalAlignment.Center;
        Content = Ui.Column(12, surface, replayButton);
        Loaded += (_, _) => _ = PlayAsync();
    }

    private void AddStrokes(StrokePresentation presentation)
    {
        for (var index = 0; index < presentation.Paths.Count; index++)
        {
            strokePaths.Add(canvas.AddStroke(presentation.Paths[index], Theme.Ink));
        }

        // Wide, invisible copies on top, so that thin strokes are easy to tap.
        for (var index = 0; index < presentation.Paths.Count; index++)
        {
            var strokeIndex = index;
            var target = canvas.AddStroke(presentation.Paths[index], Microsoft.UI.Colors.Transparent, 11);
            AutomationProperties.SetName(target, $"Stroke {index + 1}");
            target.Tapped += async (_, _) => await ChooseStrokeAsync(strokeIndex);
            tapTargets.Add(target);
        }
    }

    private async Task ChooseStrokeAsync(int strokeIndex)
    {
        if (!IsAnswered)
        {
            await SubmitAsync(Answers.StrokeOrder(strokeIndex));
        }
    }

    /// <summary>Plays the strokes in the shown (wrong) order, or after the answer in the right one.</summary>
    private async Task PlayAsync()
    {
        if (strokes is null)
        {
            return;
        }

        animation?.Cancel();
        var cancellation = new CancellationTokenSource();
        animation = cancellation;

        var order = IsAnswered ? Enumerable.Range(0, strokes.Paths.Count).ToList() : question.ShownOrder.ToList();
        var pathsInOrder = order.Select(index => strokePaths[index]).ToList();
        var lengthsInOrder = order.Select(index => StrokeCanvas.MeasureLength(strokes.Points[index])).ToList();
        await StrokeCanvas.AnimateStrokesAsync(pathsInOrder, lengthsInOrder, Theme.UsesAnimations, cancellation.Token);
    }

    public override void Stop() => animation?.Cancel();

    public override void ShowResult(Feedback feedback)
    {
        foreach (var target in tapTargets)
        {
            target.IsHitTestVisible = false;
        }

        foreach (var swappedStroke in question.SwappedStrokes)
        {
            strokePaths[swappedStroke].Stroke = new SolidColorBrush(Theme.Accent);
        }

        replayButton.Content = Ui.Row(6, Ui.Icon(Glyphs.Play, 14), new TextBlock { Text = "Play the right order" });
        _ = PlayAsync();
    }
}
