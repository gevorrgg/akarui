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
        var label = Ui.Muted(CardRowNames.Of(row.Row), Theme, Ui.CaptionSize);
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
