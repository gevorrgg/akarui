using Akarui.Linux.Controls;
using Akarui.Linux.Services;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views.Questions;

/// <summary>What a question asks about: a character, a word, a sentence, a sound, part of a kanji.</summary>
public static class PromptView
{
    public const double DisplaySize = 40;
    private const int TimeBeforeFlash = 700;

    public static Gtk.Box Create(Prompt prompt, QuestionContext context)
    {
        var theme = context.Theme;
        var column = Ui.Column(10);
        column.SetHalign(Gtk.Align.Center);

        switch (prompt)
        {
            case CardPrompt card:
                column.Append(BigCharacter(card.Symbol, theme));
                break;

            case TextPrompt text:
                column.Append(CreateTextPrompt(text, theme));
                AddNote(column, text.Note);
                break;

            case PairPrompt pair:
                column.Append(BigCharacter(pair.Symbol, theme));
                column.Append(Ui.Centered(Ui.Text(pair.Text, "title-text")));
                break;

            case FlashPrompt flash:
                column.Append(CreateFlashPrompt(flash, theme));
                break;

            case AudioPrompt audio:
                column.Append(CreateAudioPrompt(audio, context));
                break;

            case WordPrompt word:
                AddWordPrompt(column, word, context);
                break;

            case SentencePrompt sentence:
                AddSentencePrompt(column, sentence, theme);
                break;

            case PartialKanjiPrompt partial:
                column.Append(CreatePartialKanji(partial, context));
                AddNote(column, partial.Note);
                break;

            case FamilyPrompt family:
                column.Append(CreateRelatives(family, context));
                column.Append(BigCharacter(family.Symbol, theme));
                break;
        }

        return column;
    }

    public static Gtk.Label BigCharacter(string symbol, Theme theme)
    {
        var character = Ui.Japanese(symbol, theme, theme.CharacterSize);
        character.SetHalign(Gtk.Align.Center);

        return character;
    }

    private static void AddNote(Gtk.Box column, string? note)
    {
        if (!string.IsNullOrEmpty(note))
        {
            column.Append(Ui.Centered(Ui.Muted(note)));
        }
    }

    private static Gtk.Label CreateTextPrompt(TextPrompt prompt, Theme theme)
    {
        var isJapanese = prompt.IsJapanese == true;

        if (isJapanese)
        {
            var japanese = Ui.Japanese(prompt.Text, theme, DisplaySize);
            japanese.SetJustify(Gtk.Justification.Center);

            return Ui.Centered(japanese);
        }

        return Ui.Centered(Ui.Text(prompt.Text, "headline-text"));
    }

    /// <summary>Ready, then the character for a moment, then covered again.</summary>
    private static Gtk.Widget CreateFlashPrompt(FlashPrompt prompt, Theme theme)
    {
        var size = (int)(theme.CharacterSize * 1.2);
        var stack = Gtk.Stack.New();
        stack.SetSizeRequest(size, size);
        stack.SetHalign(Gtk.Align.Center);

        var cover = Gtk.Box.New(Gtk.Orientation.Vertical, 0);
        cover.AddCssClass("surface");
        cover.SetSizeRequest((int)theme.CharacterSize, (int)theme.CharacterSize);
        cover.SetHalign(Gtk.Align.Center);
        cover.SetValign(Gtk.Align.Center);
        cover.SetTooltipText("Get ready");

        stack.AddNamed(cover, "cover");
        stack.AddNamed(BigCharacter(prompt.Symbol, theme), "character");
        stack.SetVisibleChildName("cover");
        _ = FlashAsync(stack, prompt);

        return stack;
    }

    private static async Task FlashAsync(Gtk.Stack stack, FlashPrompt prompt)
    {
        await Task.Delay(TimeBeforeFlash);
        stack.SetVisibleChildName("character");
        await Task.Delay(prompt.VisibleMilliseconds);
        stack.SetVisibleChildName("cover");
    }

    private static Gtk.Box CreateAudioPrompt(AudioPrompt prompt, QuestionContext context)
    {
        var theme = context.Theme;
        var playButton = Ui.IconButton(Ui.Icons.Speaker, "Play again", () => context.App.Say(prompt.Speech));
        playButton.AddCssClass("speaker");
        playButton.SetSizeRequest(72, 72);
        playButton.SetHalign(Gtk.Align.Center);

        var slowerButton = Ui.TextButton("Slower", () => context.App.SaySlowly(prompt.Speech));
        slowerButton.SetHalign(Gtk.Align.Center);

        var column = Ui.Column(8, playButton, slowerButton);

        if (!context.App.Speech.IsAvailable)
        {
            column.Append(Ui.Centered(Ui.Text("This question needs a Japanese voice, and none is installed. See Settings → Sound.")));
        }

        var hasMaskedWord = prompt.WordText is not null && prompt.HiddenKanji is not null;

        if (hasMaskedWord)
        {
            column.Append(CreateMaskedWord(prompt.WordText!, prompt.HiddenKanji!, theme));
        }

        AddNote(column, prompt.Note);

        return column;
    }

    private static Gtk.Box CreateMaskedWord(string wordText, string hiddenKanji, Theme theme)
    {
        var row = Ui.Row(2);
        row.SetHalign(Gtk.Align.Center);

        foreach (var letter in SplitLetters(wordText))
        {
            var isHidden = letter == hiddenKanji;
            Gtk.Widget letterWidget = isHidden ? BlankLetter(DisplaySize) : Ui.Japanese(letter, theme, DisplaySize);
            row.Append(letterWidget);
        }

        return row;
    }

    public static Gtk.Widget BlankLetter(double size)
    {
        var blank = Gtk.Box.New(Gtk.Orientation.Vertical, 0);
        blank.AddCssClass("blank");
        blank.SetSizeRequest((int)size, (int)size);
        blank.SetMarginStart(2);
        blank.SetMarginEnd(2);
        blank.SetValign(Gtk.Align.Center);

        return blank;
    }

    /// <summary>Letters, keeping characters outside the basic plane whole.</summary>
    public static IEnumerable<string> SplitLetters(string text)
    {
        var letters = System.Globalization.StringInfo.GetTextElementEnumerator(text);

        while (letters.MoveNext())
        {
            yield return letters.GetTextElement();
        }
    }

    private static void AddWordPrompt(Gtk.Box column, WordPrompt prompt, QuestionContext context)
    {
        var theme = context.Theme;
        var word = context.FindWord(prompt.WordText);
        var letters = Ui.Row(2);
        letters.SetHalign(Gtk.Align.Center);
        IReadOnlyList<FuriganaSegment> segments = word?.Segments ?? [new FuriganaSegment(prompt.WordText, null, false)];

        foreach (var segment in segments)
        {
            var isShownAsKana = segment.Text == prompt.AsKana && segment.Reading is not null;

            if (isShownAsKana)
            {
                letters.Append(Ui.Japanese(segment.Reading!, theme, DisplaySize, "accent-text"));
                continue;
            }

            foreach (var letter in SplitLetters(segment.Text))
            {
                letters.Append(CreateWordLetter(letter, prompt, context));
            }
        }

        column.Append(letters);

        var showsReading = prompt.ShowsReading == true && word is not null;

        if (showsReading)
        {
            var reading = Ui.Japanese(word!.Reading, theme, Ui.TitleSize, "muted");
            reading.SetHalign(Gtk.Align.Center);
            column.Append(reading);
        }

        AddNote(column, prompt.Note);
    }

    private static Gtk.Widget CreateWordLetter(string letter, WordPrompt prompt, QuestionContext context)
    {
        var theme = context.Theme;

        if (letter == prompt.Blank)
        {
            return BlankLetter(DisplaySize);
        }

        var isHighlighted = letter == prompt.Highlight;
        var colorClass = isHighlighted ? "accent-text" : null;
        var letterText = Ui.Japanese(letter, theme, DisplaySize, colorClass);
        letterText.SetHalign(Gtk.Align.Center);
        var card = context.FindCard(letter);
        var showsMeaning = prompt.ShowsKanjiMeanings == true && card is not null && card.IsKanji;

        if (!showsMeaning)
        {
            return letterText;
        }

        var firstMeaning = card!.Meaning.Split(", ")[0];
        var meaning = Ui.Centered(Ui.Muted(firstMeaning, "caption-text"));
        meaning.SetMaxWidthChars(12);

        return Ui.Column(0, letterText, meaning);
    }

    private static void AddSentencePrompt(Gtk.Box column, SentencePrompt prompt, Theme theme)
    {
        var hidesTranslation = prompt.HidesTranslation == true;
        var sentence = Furigana.Create(prompt.Segments, theme, Ui.HeadlineSize, showsReadings: true, hidesTargetReading: hidesTranslation, wraps: true);
        column.Append(sentence);

        if (!hidesTranslation)
        {
            column.Append(Ui.Centered(Ui.Text(prompt.Translation, "body-large")));
        }

        AddNote(column, prompt.Note);
    }

    /// <summary>The kanji with some strokes left out.</summary>
    private static Gtk.Widget CreatePartialKanji(PartialKanjiPrompt prompt, QuestionContext context)
    {
        var theme = context.Theme;
        var strokes = context.FindStrokes(prompt.Symbol);

        if (strokes is null)
        {
            return BigCharacter(prompt.Symbol, theme);
        }

        var canvas = new StrokeCanvas(theme.CharacterSize * 1.3);

        for (var strokeIndex = 0; strokeIndex < strokes.Paths.Count; strokeIndex++)
        {
            var isHidden = prompt.HiddenStrokes.Contains(strokeIndex);

            if (!isHidden)
            {
                canvas.AddStroke(strokes.Paths[strokeIndex], strokes.Points[strokeIndex], theme.Ink);
            }
        }

        canvas.Area.SetTooltipText("A kanji with some strokes missing");

        return canvas.Area;
    }

    /// <summary>Kanji that share a part and a sound, with their on'yomi, as a hint to the family's reading.</summary>
    private static Gtk.FlowBox CreateRelatives(FamilyPrompt prompt, QuestionContext context)
    {
        var theme = context.Theme;
        var relatives = Ui.WrappingRow(18, centersLines: true);

        foreach (var relative in prompt.Relatives)
        {
            var card = context.FindCard(relative);
            var onReading = card?.Readings.FirstOrDefault(reading => reading.Kind == "on");
            var symbol = Ui.Japanese(relative, theme, DisplaySize);
            var reading = Ui.Japanese(onReading?.Stem ?? "", theme, Ui.BodySize, "muted");
            reading.SetHalign(Gtk.Align.Center);
            relatives.Append(Ui.Column(0, symbol, reading));
        }

        return relatives;
    }

    public static Gtk.Label Instruction(string text)
    {
        return Ui.Centered(Ui.Text(text, "title-text"));
    }
}
