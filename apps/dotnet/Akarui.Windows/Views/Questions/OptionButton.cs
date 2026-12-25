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

/// <summary>How an answer button looks: open to choose, chosen, shown right or wrong, or dimmed after the answer.</summary>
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
    }

    /// <summary>What this option stands for, shown after a miss to compare the options.</summary>
    public void ShowExplanation()
    {
        if (explanation is not null)
        {
            explanation.Visibility = Visibility.Visible;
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
