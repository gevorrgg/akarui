using Akarui.Shared.Protocol;
using Akarui.Windows.Controls;
using Akarui.Windows.Services;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Akarui.Windows.Views.Questions;

/// <summary>What a question asks about: a character, a word, a sentence, a sound, part of a kanji.</summary>
public static class PromptView
{
    private const int TimeBeforeFlash = 700;

    public static StackPanel Create(Prompt prompt, QuestionContext context)
    {
        var theme = context.Theme;
        var column = Ui.Column(10);
        column.HorizontalAlignment = HorizontalAlignment.Center;

        switch (prompt)
        {
            case CardPrompt card:
                column.Children.Add(BigCharacter(card.Symbol, theme));
                break;

            case TextPrompt text:
                column.Children.Add(CreateTextPrompt(text, theme));
                AddNote(column, text.Note, theme);
                break;

            case PairPrompt pair:
                column.Children.Add(BigCharacter(pair.Symbol, theme));
                column.Children.Add(CenteredText(pair.Text, theme, Ui.TitleSize));
                break;

            case FlashPrompt flash:
                column.Children.Add(CreateFlashPrompt(flash, theme));
                break;

            case AudioPrompt audio:
                column.Children.Add(CreateAudioPrompt(audio, context));
                break;

            case WordPrompt word:
                AddWordPrompt(column, word, context);
                break;

            case SentencePrompt sentence:
                AddSentencePrompt(column, sentence, theme);
                break;

            case PartialKanjiPrompt partial:
                column.Children.Add(CreatePartialKanji(partial, context));
                AddNote(column, partial.Note, theme);
                break;

            case FamilyPrompt family:
                column.Children.Add(CreateRelatives(family, context));
                column.Children.Add(BigCharacter(family.Symbol, theme));
                break;
        }

        return column;
    }

    public static TextBlock BigCharacter(string symbol, Theme theme)
    {
        var character = Ui.Japanese(symbol, theme, theme.CharacterSize);
        character.HorizontalAlignment = HorizontalAlignment.Center;
        character.LineHeight = theme.CharacterSize * 1.15;

        return character;
    }

    private static TextBlock CenteredText(string text, Theme theme, double size)
    {
        var block = Ui.Text(text, theme, size);
        block.HorizontalAlignment = HorizontalAlignment.Center;
        block.TextAlignment = TextAlignment.Center;

        return block;
    }

    private static void AddNote(StackPanel column, string? note, Theme theme)
    {
        if (string.IsNullOrEmpty(note))
        {
            return;
        }

        var noteText = Ui.Muted(note, theme);
        noteText.HorizontalAlignment = HorizontalAlignment.Center;
        noteText.TextAlignment = TextAlignment.Center;
        column.Children.Add(noteText);
    }

    private static TextBlock CreateTextPrompt(TextPrompt prompt, Theme theme)
    {
        var isJapanese = prompt.IsJapanese == true;
        var block = isJapanese ? Ui.Japanese(prompt.Text, theme, Ui.DisplaySize) : Ui.Text(prompt.Text, theme, Ui.HeadlineSize);
        block.HorizontalAlignment = HorizontalAlignment.Center;
        block.TextAlignment = TextAlignment.Center;

        return block;
    }

    /// <summary>Ready, then the character for a moment, then covered again.</summary>
    private static Grid CreateFlashPrompt(FlashPrompt prompt, Theme theme)
    {
        var area = new Grid { Height = theme.CharacterSize * 1.2, MinWidth = theme.CharacterSize * 1.2 };
        var cover = new Border
        {
            Background = new SolidColorBrush(theme.Ghost),
            CornerRadius = new CornerRadius(Theme.CardRadius),
            Width = theme.CharacterSize,
            Height = theme.CharacterSize,
        };

        AutomationProperties.SetName(cover, "Get ready");
        area.Children.Add(cover);
        area.Loaded += async (_, _) => await FlashAsync(area, cover, prompt, theme);

        return area;
    }

    private static async Task FlashAsync(Grid area, Border cover, FlashPrompt prompt, Theme theme)
    {
        await Task.Delay(TimeBeforeFlash);
        var character = BigCharacter(prompt.Symbol, theme);
        area.Children.Clear();
        area.Children.Add(character);

        await Task.Delay(prompt.VisibleMilliseconds);
        area.Children.Clear();
        AutomationProperties.SetName(cover, "Covered");
        area.Children.Add(cover);
    }

    private static StackPanel CreateAudioPrompt(AudioPrompt prompt, QuestionContext context)
    {
        var theme = context.Theme;
        var playButton = Ui.IconButton(Glyphs.Speaker, "Play again", (_, _) => context.App.Say(prompt.Speech), 72);
        playButton.Background = new SolidColorBrush(theme.AccentSoft);
        playButton.Foreground = new SolidColorBrush(theme.Accent);
        playButton.BorderThickness = new Thickness(0);
        playButton.HorizontalAlignment = HorizontalAlignment.Center;

        var slowerButton = Ui.TextButton("Slower", (_, _) => context.App.SaySlowly(prompt.Speech));
        slowerButton.HorizontalAlignment = HorizontalAlignment.Center;

        var column = Ui.Column(8, playButton, slowerButton);

        if (!context.App.Speech.IsAvailable)
        {
            column.Children.Add(CenteredText("This question needs a Japanese voice, and Windows has none installed. Add one in Settings → Sound.", theme, Ui.BodySize));
        }

        var hasMaskedWord = prompt.WordText is not null && prompt.HiddenKanji is not null;

        if (hasMaskedWord)
        {
            column.Children.Add(CreateMaskedWord(prompt.WordText!, prompt.HiddenKanji!, theme));
        }

        AddNote(column, prompt.Note, theme);

        return column;
    }

    private static StackPanel CreateMaskedWord(string wordText, string hiddenKanji, Theme theme)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2, HorizontalAlignment = HorizontalAlignment.Center };

        foreach (var letter in SplitLetters(wordText))
        {
            var isHidden = letter == hiddenKanji;
            row.Children.Add(isHidden ? BlankLetter(theme, Ui.DisplaySize) : Ui.Japanese(letter, theme, Ui.DisplaySize));
        }

        return row;
    }

    public static Border BlankLetter(Theme theme, double size)
    {
        return new Border
        {
            Width = size,
            Height = size,
            Margin = new Thickness(2, size * 0.15, 2, 0),
            BorderBrush = new SolidColorBrush(theme.Accent),
            BorderThickness = new Thickness(0, 0, 0, 3),
            Background = new SolidColorBrush(theme.AccentSoft),
            CornerRadius = new CornerRadius(6),
        };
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

    private static void AddWordPrompt(StackPanel column, WordPrompt prompt, QuestionContext context)
    {
        var theme = context.Theme;
        var word = context.FindWord(prompt.WordText);
        var letters = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2, HorizontalAlignment = HorizontalAlignment.Center };
        var segments = word?.Segments ?? [new FuriganaSegment(prompt.WordText, null, false)];

        foreach (var segment in segments)
        {
            var isShownAsKana = segment.Text == prompt.AsKana && segment.Reading is not null;

            if (isShownAsKana)
            {
                letters.Children.Add(CreateKanaInPlace(segment.Reading!, theme));
                continue;
            }

            foreach (var letter in SplitLetters(segment.Text))
            {
                letters.Children.Add(CreateWordLetter(letter, prompt, context));
            }
        }

        column.Children.Add(letters);

        var showsReading = prompt.ShowsReading == true && word is not null;

        if (showsReading)
        {
            var reading = Ui.Japanese(word!.Reading, theme, Ui.TitleSize, theme.Muted);
            reading.HorizontalAlignment = HorizontalAlignment.Center;
            column.Children.Add(reading);
        }

        AddNote(column, prompt.Note, theme);
    }

    private static Border CreateKanaInPlace(string reading, Theme theme)
    {
        var kana = Ui.Japanese(reading, theme, Ui.DisplaySize, theme.Accent);

        return new Border
        {
            Child = kana,
            Background = new SolidColorBrush(theme.AccentSoft),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(4, 0, 4, 0),
        };
    }

    private static FrameworkElement CreateWordLetter(string letter, WordPrompt prompt, QuestionContext context)
    {
        var theme = context.Theme;

        if (letter == prompt.Blank)
        {
            return BlankLetter(theme, Ui.DisplaySize);
        }

        var isHighlighted = letter == prompt.Highlight;
        var color = isHighlighted ? theme.Accent : theme.Ink;
        var letterText = Ui.Japanese(letter, theme, Ui.DisplaySize, color);
        letterText.HorizontalAlignment = HorizontalAlignment.Center;
        var card = context.FindCard(letter);
        var showsMeaning = prompt.ShowsKanjiMeanings == true && card is not null && card.IsKanji;

        if (!showsMeaning)
        {
            return letterText;
        }

        var firstMeaning = card!.Meaning.Split(", ")[0];
        var meaning = Ui.Muted(firstMeaning, theme, Ui.CaptionSize);
        meaning.HorizontalAlignment = HorizontalAlignment.Center;
        meaning.MaxWidth = 90;
        meaning.TextAlignment = TextAlignment.Center;

        return Ui.Column(0, letterText, meaning);
    }

    private static void AddSentencePrompt(StackPanel column, SentencePrompt prompt, Theme theme)
    {
        var hidesTranslation = prompt.HidesTranslation == true;
        var sentence = Furigana.Create(prompt.Segments, theme, Ui.HeadlineSize, showsReadings: true, hidesTargetReading: hidesTranslation);
        sentence.CentersLines = true;
        column.Children.Add(sentence);

        if (!hidesTranslation)
        {
            column.Children.Add(CenteredText(prompt.Translation, theme, Ui.BodyLargeSize));
        }

        AddNote(column, prompt.Note, theme);
    }

    /// <summary>The kanji with some strokes left out.</summary>
    private static UIElement CreatePartialKanji(PartialKanjiPrompt prompt, QuestionContext context)
    {
        var theme = context.Theme;
        var strokes = context.FindStrokes(prompt.Symbol);
        var canvas = new StrokeCanvas(theme, theme.CharacterSize * 1.3) { HorizontalAlignment = HorizontalAlignment.Center };

        if (strokes is null)
        {
            return BigCharacter(prompt.Symbol, theme);
        }

        for (var strokeIndex = 0; strokeIndex < strokes.Paths.Count; strokeIndex++)
        {
            var isHidden = prompt.HiddenStrokes.Contains(strokeIndex);

            if (!isHidden)
            {
                canvas.AddStroke(strokes.Paths[strokeIndex], theme.Ink);
            }
        }

        AutomationProperties.SetName(canvas, "A kanji with some strokes missing");

        return canvas;
    }

    /// <summary>Kanji that share a part and a sound, with their on'yomi, as a hint to the family's reading.</summary>
    private static WrapPanel CreateRelatives(FamilyPrompt prompt, QuestionContext context)
    {
        var theme = context.Theme;
        var relatives = new WrapPanel { Spacing = 18, CentersLines = true, HorizontalAlignment = HorizontalAlignment.Center };

        foreach (var relative in prompt.Relatives)
        {
            var card = context.FindCard(relative);
            var onReading = card?.Readings.FirstOrDefault(reading => reading.Kind == "on");
            var symbol = Ui.Japanese(relative, theme, Ui.DisplaySize);
            symbol.HorizontalAlignment = HorizontalAlignment.Center;
            var reading = Ui.Japanese(onReading?.Stem ?? "", theme, Ui.BodySize, theme.Muted);
            reading.HorizontalAlignment = HorizontalAlignment.Center;
            relatives.Children.Add(Ui.Column(0, symbol, reading));
        }

        return relatives;
    }

    public static TextBlock Instruction(string text, Theme theme)
    {
        var instruction = Ui.Text(text, theme, Ui.TitleSize);
        instruction.FontWeight = FontWeights.SemiBold;
        instruction.TextAlignment = TextAlignment.Center;
        instruction.HorizontalAlignment = HorizontalAlignment.Center;

        return instruction;
    }
}
