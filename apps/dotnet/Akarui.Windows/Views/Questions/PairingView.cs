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
