using Akarui.Shared;
using Akarui.Shared.Protocol;
using Akarui.Windows.Controls;
using Akarui.Windows.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace Akarui.Windows.Views.Questions;

/// <summary>Match each item on the left with its partner on the right.</summary>
public sealed class PairingView : QuestionView
{
    private readonly PairingQuestion question;
    private readonly Dictionary<string, Pair> pairsById;
    private readonly Dictionary<string, Button> leftButtons = [];
    private readonly Dictionary<string, Button> rightButtons = [];
    private readonly HashSet<string> matchedIds = [];
    private readonly HashSet<string> mistakenIds = [];
    private (string Side, string Id)? selected;
    private readonly List<Button> rejectedButtons = [];
    private readonly StackPanel leftColumn = Ui.Column(10);
    private readonly StackPanel rightColumn = Ui.Column(10);

    public PairingView(QuestionContext context) : base(context)
    {
        question = (PairingQuestion)context.Question;
        pairsById = question.Pairs.ToDictionary(pair => pair.Id);

        foreach (var id in question.LeftOrder)
        {
            var button = CreateTile(CreateLeftContent(id, showsReadings: question.ShowsReadings), "left", id);
            leftButtons[id] = button;
            leftColumn.Children.Add(button);
        }

        foreach (var id in question.RightOrder)
        {
            var button = CreateTile(CreateRightContent(id), "right", id);
            rightButtons[id] = button;
            rightColumn.Children.Add(button);
        }

        var board = new Grid { ColumnSpacing = 14 };
        board.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        board.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Grid.SetColumn(rightColumn, 1);
        board.Children.Add(leftColumn);
        board.Children.Add(rightColumn);
        Content = board;
    }

    private UIElement CreateLeftContent(string id, bool showsReadings)
    {
        var left = pairsById[id].Left;

        if (question.LeftIsMarkup)
        {
            var segments = FuriganaMarkup.Parse(left);
            var word = Furigana.Create(segments, Theme, Ui.TitleSize, showsReadings);
            word.HorizontalAlignment = HorizontalAlignment.Center;

            return word;
        }

        return Ui.Japanese(left, Theme, Ui.HeadlineSize);
    }

    private TextBlock CreateRightContent(string id)
    {
        var right = pairsById[id].Right;
        var text = question.RightIsJapanese ? Ui.Japanese(right, Theme, Ui.TitleSize) : Ui.Text(right, Theme, Ui.BodyLargeSize);
        text.TextAlignment = TextAlignment.Center;

        return text;
    }

    private Button CreateTile(UIElement content, string side, string id)
    {
        var button = new Button
        {
            Content = content,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            MinHeight = Theme.RowHeight + 14,
            Padding = new Thickness(12, 8, 12, 8),
            CornerRadius = new CornerRadius(Theme.OptionRadius),
            BorderThickness = new Thickness(2),
        };

        AutomationProperties.SetName(button, DescribeTile(side, id));
        button.Click += async (_, _) => await ChooseAsync(side, id);
        Paint(button, Theme.Surface, Theme.Ghost);

        return button;
    }

    /// <summary>The tile's text for screen readers, without the furigana markup.</summary>
    private string DescribeTile(string side, string id)
    {
        var pair = pairsById[id];

        if (side == "right")
        {
            return pair.Right;
        }

        var segments = FuriganaMarkup.Parse(pair.Left);
        var segmentTexts = segments.Select(segment => segment.Text);

        return string.Concat(segmentTexts);
    }

    private static void Paint(Button button, Color background, Color border)
    {
        button.Background = new SolidColorBrush(background);
        button.BorderBrush = new SolidColorBrush(border);
    }

    private async Task ChooseAsync(string side, string id)
    {
        var isUnavailable = IsAnswered || matchedIds.Contains(id);

        if (isUnavailable)
        {
            return;
        }

        ClearRejection();
        var isFirstOfPair = selected is null || selected.Value.Side == side;

        if (isFirstOfPair)
        {
            Select(side, id);

            return;
        }

        var previous = selected!.Value;
        Unselect();

        if (previous.Id == id)
        {
            await MatchAsync(id);

            return;
        }

        var leftId = side == "left" ? id : previous.Id;
        mistakenIds.Add(leftId);
        Reject(ButtonOf(side, id), ButtonOf(previous.Side, previous.Id));
    }

    private Button ButtonOf(string side, string id) => side == "left" ? leftButtons[id] : rightButtons[id];

    private void Select(string side, string id)
    {
        Unselect();
        selected = (side, id);
        Paint(ButtonOf(side, id), Theme.AccentSoft, Theme.Accent);
    }

    private void Unselect()
    {
        if (selected is (string side, string id) && !matchedIds.Contains(id))
        {
            Paint(ButtonOf(side, id), Theme.Surface, Theme.Ghost);
        }

        selected = null;
    }

    private async Task MatchAsync(string id)
    {
        matchedIds.Add(id);
        Paint(leftButtons[id], Theme.GoodSoft, Theme.Good);
        Paint(rightButtons[id], Theme.GoodSoft, Theme.Good);

        var isComplete = matchedIds.Count == question.Pairs.Count;

        if (isComplete)
        {
            await SubmitAsync(Answers.Pairing(mistakenIds));
        }
    }

    private void Reject(params Button[] buttons)
    {
        foreach (var button in buttons)
        {
            Paint(button, Theme.MissedSoft, Theme.Missed);
            rejectedButtons.Add(button);
        }
    }

    private void ClearRejection()
    {
        foreach (var button in rejectedButtons)
        {
            Paint(button, Theme.Surface, Theme.Ghost);
        }

        rejectedButtons.Clear();
    }

    public override void ShowResult(Feedback feedback)
    {
        ClearRejection();

        foreach (var id in question.LeftOrder)
        {
            var button = leftButtons[id];
            button.IsHitTestVisible = false;
            button.Content = CreateLeftContent(id, showsReadings: true);
            Paint(button, Theme.GoodSoft, Theme.Good);
        }

        // Each partner moves next to its pair, so the result reads row by row.
        rightColumn.Children.Clear();

        foreach (var id in question.LeftOrder)
        {
            var button = rightButtons[id];
            button.IsHitTestVisible = false;
            Paint(button, Theme.GoodSoft, Theme.Good);
            rightColumn.Children.Add(button);
        }
    }
}

/// <summary>Build the answer from tiles, such as the parts of a kanji or the kana of a reading.</summary>
public sealed class TilesView : QuestionView
{
    private readonly TilesQuestion question;
    private readonly List<int> chosenIndexes = [];
    private readonly StackPanel slots = new() { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Center };
    private readonly WrapPanel supply = new() { Spacing = 8, CentersLines = true };
    private readonly Button checkButton;
    private readonly StackPanel column;

    public TilesView(QuestionContext context) : base(context)
    {
        question = (TilesQuestion)context.Question;
        checkButton = Ui.PrimaryButton("Check", async (_, _) => await CheckAsync());
        checkButton.HorizontalAlignment = HorizontalAlignment.Stretch;

        column = Ui.Column(Theme.Gap * 1.5, PromptView.Create(question.Prompt, context), slots, supply, checkButton);
        Content = column;
        Redraw();
    }

    private bool IsFull => chosenIndexes.Count == question.Solution.Count;

    private void Redraw()
    {
        slots.Children.Clear();

        for (var position = 0; position < question.Solution.Count; position++)
        {
            slots.Children.Add(CreateSlot(position));
        }

        supply.Children.Clear();

        for (var tileIndex = 0; tileIndex < question.Tiles.Count; tileIndex++)
        {
            supply.Children.Add(CreateSupplyTile(tileIndex));
        }

        checkButton.IsEnabled = IsFull;
    }

    private Button CreateSlot(int position)
    {
        var isFilled = position < chosenIndexes.Count;
        var tile = isFilled ? question.Tiles[chosenIndexes[position]] : "";
        var slot = new Button
        {
            Content = Ui.Japanese(tile, Theme, 34),
            Width = 68,
            Height = 68,
            CornerRadius = new CornerRadius(Theme.ControlRadius),
            BorderThickness = new Thickness(2),
            BorderBrush = new SolidColorBrush(isFilled ? Theme.Accent : Theme.Ghost),
            Background = new SolidColorBrush(isFilled ? Theme.AccentSoft : Theme.Page),
            IsEnabled = isFilled && !IsAnswered,
        };

        AutomationProperties.SetName(slot, isFilled ? $"Remove {tile}" : "Empty");
        slot.Click += (_, _) => RemoveAt(position);

        return slot;
    }

    private Button CreateSupplyTile(int tileIndex)
    {
        var tile = question.Tiles[tileIndex];
        var content = Ui.Column(0, Ui.Centered(Ui.Japanese(tile, Theme, 30)));

        if (question.ShowsComponentNames)
        {
            var name = Ui.Muted(Context.FindComponentName(tile), Theme, Ui.CaptionSize);
            name.HorizontalAlignment = HorizontalAlignment.Center;
            content.Children.Add(name);
        }

        var isUsed = chosenIndexes.Contains(tileIndex);
        var button = new Button
        {
            Content = content,
            MinWidth = 64,
            MinHeight = 64,
            CornerRadius = new CornerRadius(Theme.ControlRadius),
            Background = new SolidColorBrush(Theme.Surface),
            IsEnabled = !isUsed && !IsFull,
        };

        button.Click += (_, _) => Add(tileIndex);

        return button;
    }

    private void Add(int tileIndex)
    {
        if (!IsFull && !IsAnswered)
        {
            chosenIndexes.Add(tileIndex);
            Redraw();
        }
    }

    private void RemoveAt(int position)
    {
        if (!IsAnswered && position < chosenIndexes.Count)
        {
            chosenIndexes.RemoveAt(position);
            Redraw();
        }
    }

    private async Task CheckAsync()
    {
        var tilesInOrder = chosenIndexes.Select(index => question.Tiles[index]);
        await SubmitAsync(Answers.Tiles(tilesInOrder));
    }

    public override void ShowResult(Feedback feedback)
    {
        Redraw();
        supply.Visibility = Visibility.Collapsed;
        checkButton.Visibility = Visibility.Collapsed;

        var separator = question.ShowsComponentNames ? " + " : "";
        var solution = string.Join(separator, question.Solution);
        column.Children.Add(TypingView.CreateSolutionLine(solution, isJapanese: true, Theme));
    }
}

/// <summary>Find the kanji with each meaning in a short text.</summary>
public sealed class PassageView : QuestionView
{
    private readonly PassageQuestion question;
    private readonly Dictionary<string, string> foundSymbols = [];
    private readonly TextBlock goalText;

    public PassageView(QuestionContext context) : base(context)
    {
        question = (PassageQuestion)context.Question;
        goalText = Ui.Text("", Theme, Ui.TitleSize);
        goalText.HorizontalAlignment = HorizontalAlignment.Center;
        goalText.TextAlignment = TextAlignment.Center;
        AutomationProperties.SetLiveSetting(goalText, Microsoft.UI.Xaml.Automation.Peers.AutomationLiveSetting.Polite);

        var lines = Ui.Column(18);

        foreach (var line in question.Lines)
        {
            lines.Children.Add(CreateTappableLine(line));
        }

        Content = Ui.Column(Theme.Gap * 1.5, goalText, lines);
        ShowCurrentGoal();
    }

    private PassageGoal? CurrentGoal
    {
        get
        {
            var foundCount = foundSymbols.Count;

            return foundCount < question.Goals.Count ? question.Goals[foundCount] : null;
        }
    }

    private void ShowCurrentGoal()
    {
        goalText.Text = CurrentGoal?.Meaning ?? "";
    }

    private WrapPanel CreateTappableLine(PassageLine line)
    {
        var letters = new WrapPanel { Spacing = 0 };

        foreach (var segment in line.Segments)
        {
            var isTappable = segment.Reading is not null;

            foreach (var letter in PromptView.SplitLetters(segment.Text))
            {
                letters.Children.Add(isTappable ? CreateLetterButton(letter) : Ui.Japanese(letter, Theme, Ui.HeadlineSize));
            }
        }

        return letters;
    }

    private Button CreateLetterButton(string letter)
    {
        var button = new Button
        {
            Content = Ui.Japanese(letter, Theme, Ui.HeadlineSize),
            Padding = new Thickness(2, 0, 2, 0),
            Margin = new Thickness(1, 0, 1, 0),
            CornerRadius = new CornerRadius(6),
            BorderThickness = new Thickness(0, 0, 0, 2),
            BorderBrush = new SolidColorBrush(Theme.Ghost),
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
        };

        button.Click += async (_, _) => await ChooseAsync(letter);

        return button;
    }

    private async Task ChooseAsync(string letter)
    {
        var goal = CurrentGoal;

        if (IsAnswered || goal is null)
        {
            return;
        }

        foundSymbols[goal.Symbol] = letter;
        ShowCurrentGoal();

        var isLastGoal = foundSymbols.Count == question.Goals.Count;

        if (isLastGoal)
        {
            await SubmitAsync(Answers.Passage(foundSymbols));
        }
    }

    public override void ShowResult(Feedback feedback)
    {
        var column = Ui.Column(18);

        foreach (var line in question.Lines)
        {
            var sentence = Furigana.Create(line.Segments, Theme, Ui.HeadlineSize);
            var translation = Ui.Muted(line.Translation, Theme);
            column.Children.Add(Ui.Column(4, sentence, translation));
        }

        var goals = string.Join(" · ", question.Goals.Select(goal => $"{goal.Symbol} {goal.Meaning}"));
        column.Children.Add(Ui.Muted(goals, Theme));
        Content = column;
    }
}
