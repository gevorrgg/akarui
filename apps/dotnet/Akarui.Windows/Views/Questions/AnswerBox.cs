using Akarui.Shared;
using Akarui.Shared.Protocol;
using Akarui.Windows.Controls;
using Akarui.Windows.Services;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using VirtualKey = Windows.System.VirtualKey;

namespace Akarui.Windows.Views.Questions;

/// <summary>The engine's conversion of typed text: kana while typing, and one normal form for comparing.</summary>
public sealed record TypedText(string Kana, string Reading);

/// <summary>
/// A text box for answers. For kana answers, romaji turns into hiragana while typing (as with an
/// input method), except while a Japanese keyboard is composing, which already produces kana.
/// </summary>
public sealed class AnswerBox : TextBox
{
    private static readonly Dictionary<string, string> Placeholders = new()
    {
        ["kana"] = "Kana or romaji",
        ["romaji"] = "For example: ka",
        ["meaning"] = "In English",
        ["number"] = "Number of strokes",
    };

    private readonly AppState app;
    private readonly bool convertsToKana;
    private bool isComposing;
    private bool isConverting;
    private int conversionNumber;

    public AnswerBox(AppState app, string inputKind)
    {
        this.app = app;
        convertsToKana = inputKind == "kana";

        PlaceholderText = Placeholders.GetValueOrDefault(inputKind, "");
        FontSize = Ui.TitleSize;
        MinHeight = 52;
        Padding = new Thickness(14, 10, 14, 10);
        CornerRadius = new CornerRadius(Theme.ControlRadius);
        IsSpellCheckEnabled = false;
        IsTextPredictionEnabled = false;
        AutomationProperties.SetName(this, "Your answer");

        if (convertsToKana)
        {
            FontFamily = app.Theme.CharacterFont;
            Language = "ja";
        }

        if (inputKind == "number")
        {
            InputScope = new InputScope { Names = { new InputScopeName(InputScopeNameValue.Number) } };
        }

        TextCompositionStarted += (_, _) => isComposing = true;
        TextCompositionEnded += (_, _) => isComposing = false;
        TextChanged += async (_, _) => await ConvertWhileTypingAsync();
    }

    public bool IsEmpty => Text.Trim() == "";

    private async Task ConvertWhileTypingAsync()
    {
        var shouldConvert = convertsToKana && !isComposing && !isConverting;

        if (!shouldConvert)
        {
            return;
        }

        var typedText = Text;
        conversionNumber++;
        var thisConversion = conversionNumber;
        var converted = await app.Engine.SendAsync<TypedText>("text.to-kana", new { text = typedText, isFinished = false });
        var isStillCurrent = thisConversion == conversionNumber && Text == typedText;
        var hasChanged = converted.Kana != typedText;

        if (isStillCurrent && hasChanged)
        {
            isConverting = true;
            Text = converted.Kana;
            SelectionStart = Text.Length;
            isConverting = false;
        }
    }

    /// <summary>Takes no more typing and shows the answer in green when it was right.</summary>
    public void ShowResult(bool isRight)
    {
        IsReadOnly = true;

        if (isRight)
        {
            Background = new SolidColorBrush(app.Theme.GoodSoft);
            BorderBrush = new SolidColorBrush(app.Theme.Good);
        }
    }

    /// <summary>The answer as typed, with a final "n" turned into ん for kana answers.</summary>
    public async Task<string> ReadFinishedTextAsync()
    {
        if (!convertsToKana)
        {
            return Text.Trim();
        }

        var converted = await app.Engine.SendAsync<TypedText>("text.to-kana", new { text = Text.Trim(), isFinished = true });

        return converted.Kana;
    }
}
