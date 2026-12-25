using Akarui.Linux.Controls;
using Akarui.Linux.Services;
using Akarui.Shared;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views.Questions;

/// <summary>The engine's conversion of typed text: kana while typing, and one normal form for comparing.</summary>
public sealed record TypedText(string Kana, string Reading);

/// <summary>
/// A text box for answers. For kana answers, romaji turns into hiragana while typing (as with an
/// input method). Text from a Japanese input method is already kana and passes through unchanged.
/// </summary>
public sealed class AnswerBox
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
    private bool isConverting;
    private int conversionNumber;

    public AnswerBox(AppState app, string inputKind)
    {
        this.app = app;
        convertsToKana = inputKind == "kana";

        Entry = Gtk.Entry.New();
        Entry.SetPlaceholderText(Placeholders.GetValueOrDefault(inputKind, ""));
        Entry.SetHexpand(true);
        Entry.SetTooltipText("Your answer");
        Entry.AddCssClass("title-text");

        if (convertsToKana)
        {
            Entry.AddCssClass("japanese");
        }

        if (inputKind == "number")
        {
            Entry.SetInputPurpose(Gtk.InputPurpose.Digits);
        }

        Entry.OnChanged += async (_, _) => await ConvertWhileTypingAsync();
    }

    public Gtk.Entry Entry { get; }

    public string Text
    {
        get => Entry.GetText();
        set
        {
            Entry.SetText(value);
            Entry.SetPosition(-1);
        }
    }

    public bool IsEmpty => Text.Trim() == "";

    private async Task ConvertWhileTypingAsync()
    {
        var shouldConvert = convertsToKana && !isConverting;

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
            isConverting = false;
        }
    }

    /// <summary>Takes no more typing and shows the answer in green when it was right.</summary>
    public void ShowResult(bool isRight)
    {
        Entry.SetEditable(false);

        if (isRight)
        {
            Entry.AddCssClass("right-answer");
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
