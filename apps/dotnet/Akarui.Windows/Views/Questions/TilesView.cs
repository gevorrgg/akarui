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

/// <summary>Build the answer from tiles, such as the parts of a kanji or the kana of a reading.</summary>
public sealed class TilesView : QuestionView
{
    private readonly TilesQuestion question;
    private readonly List<int> chosenIndexes = [];
    private readonly StackPanel slots = new() { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Center };
    private readonly WrapPanel supply = new() { Spacing = 8, CentersLines = true };
    private readonly Button checkButton;
    private readonly StackPanel column;
    private bool isShownAsRight;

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
            BorderBrush = new SolidColorBrush(isShownAsRight ? Theme.Good : isFilled ? Theme.Accent : Theme.Ghost),
            Background = new SolidColorBrush(isShownAsRight ? Theme.GoodSoft : isFilled ? Theme.AccentSoft : Theme.Page),
            // Not disabled after the answer: a disabled button would lose its colour.
            IsEnabled = isFilled,
            IsHitTestVisible = !IsAnswered,
            IsTabStop = !IsAnswered,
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
        isShownAsRight = feedback.IsPassed;
        Redraw();
        supply.Visibility = Visibility.Collapsed;
        checkButton.Visibility = Visibility.Collapsed;

        // The parts of a kanji are not in the panel below, which names the kanji itself.
        var missedTheParts = question.ShowsComponentNames && !feedback.IsPassed;

        if (missedTheParts)
        {
            column.Children.Add(Ui.Centered(Ui.Japanese(string.Join(" + ", question.Solution), Theme, Ui.TitleSize)));
        }
    }
}
