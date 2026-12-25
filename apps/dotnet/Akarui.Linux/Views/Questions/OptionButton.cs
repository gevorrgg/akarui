using System.Diagnostics;
using Akarui.Linux.Controls;
using Akarui.Linux.Services;
using Akarui.Shared;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views.Questions;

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
    }

    /// <summary>What this option stands for, shown after a miss to compare the options.</summary>
    public void ShowExplanation() => explanation?.SetVisible(true);
}
