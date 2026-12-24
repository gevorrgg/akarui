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
                Content = CardRowNames.Of(row),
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
