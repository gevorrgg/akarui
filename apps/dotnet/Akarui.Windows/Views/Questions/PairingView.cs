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
    private readonly PairingSelections selections;
    private (string Side, string Id)? selected;
    private readonly List<Button> rejectedButtons = [];
    private readonly Grid board = new() { ColumnSpacing = 14, RowSpacing = 10 };

    public PairingView(QuestionContext context) : base(context)
    {
        question = (PairingQuestion)context.Question;
        selections = new PairingSelections(context.Step.IsExam);
        pairsById = question.Pairs.ToDictionary(pair => pair.Id);

        // Equal columns give long labels room to wrap. Both buttons grow with the taller label.
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        board.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        board.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        for (var row = 0; row < question.LeftOrder.Count; row++)
        {
            var leftId = question.LeftOrder[row];
            var rightId = question.RightOrder[row];
            var left = CreateTile(CreateLeftContent(leftId, question.ShowsReadings), "left", leftId);
            var right = CreateTile(CreateRightContent(rightId), "right", rightId);
            leftButtons[leftId] = left;
            rightButtons[rightId] = right;
            board.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Grid.SetRow(left, row);
            Grid.SetRow(right, row);
            Grid.SetColumn(right, 1);
            board.Children.Add(left);
            board.Children.Add(right);
        }

        Content = board;
    }

    private UIElement CreateLeftContent(string id, bool showsReadings)
    {
        var left = pairsById[id].Left;

        if (question.LeftIsMarkup)
        {
            var segments = FuriganaMarkup.Parse(left);

            if (showsReadings && segments.Any(segment => segment.Reading is not null))
            {
                var word = Furigana.Create(segments, Theme, Ui.TitleSize);
                word.CentersLines = true;

                return word;
            }

            // Even unannotated words like ビューティフル come through the markup exercise.
            // A normal Japanese label can wrap inside the word, unlike a single ruby segment.
            left = string.Concat(segments.Select(segment => segment.Text));
        }

        var size = question.LeftIsMarkup ? Ui.TitleSize : Ui.HeadlineSize;
        var text = Ui.Japanese(left, Theme, size);
        text.TextAlignment = TextAlignment.Center;

        return text;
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
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Center,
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
        var isUnavailable = IsAnswered || selections.IsUsed(side, id);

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

        var leftId = side == "left" ? id : previous.Id;
        var rightId = side == "right" ? id : previous.Id;

        if (!selections.TryPair(leftId, rightId, pairsById[rightId].Right))
        {
            Reject(leftButtons[leftId], rightButtons[rightId]);

            return;
        }

        if (Context.Step.IsExam)
        {
            // Do not reveal whether the selection was right while there are tiles left.
            leftButtons[leftId].IsEnabled = false;
            rightButtons[rightId].IsEnabled = false;
        }
        else
        {
            Paint(leftButtons[leftId], Theme.GoodSoft, Theme.Good);
            Paint(rightButtons[rightId], Theme.GoodSoft, Theme.Good);
        }

        if (selections.Count == question.Pairs.Count)
        {
            await SubmitAsync(selections.Answer());
        }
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
        if (selected is (string side, string id))
        {
            Paint(ButtonOf(side, id), Theme.Surface, Theme.Ghost);
        }

        selected = null;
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
            button.IsEnabled = true;
            button.IsHitTestVisible = false;
            button.Content = CreateLeftContent(id, showsReadings: true);
            Paint(button, Theme.GoodSoft, Theme.Good);
        }

        // Each partner moves next to its pair, so the result reads row by row.
        for (var row = 0; row < question.LeftOrder.Count; row++)
        {
            var button = rightButtons[question.LeftOrder[row]];
            button.IsEnabled = true;
            button.IsHitTestVisible = false;
            Paint(button, Theme.GoodSoft, Theme.Good);
            Grid.SetRow(button, row);
        }
    }
}
