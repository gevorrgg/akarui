using Akarui.Shared.Protocol;
using Akarui.Windows.Services;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Akarui.Windows.Controls;

/// <summary>The card of a new word: the word with its reading above it, its sound, its meaning and an example.</summary>
public static class WordCardView
{
    public static StackPanel Create(WordPresentation word, AppState app)
    {
        var theme = app.Theme;
        var card = Ui.Column(theme.Gap, CreateWordWithSound(word, app), CreateMeaning(word.Meaning, theme));

        if (word.Example is ExampleSentence example)
        {
            card.Children.Add(Ui.Divider(theme));
            card.Children.Add(CreateExample(example, theme));
        }

        if (word.Kanji is { Count: > 0 } kanji)
        {
            var parts = string.Join("   ·   ", kanji.Select(part => $"{part.Symbol}  {part.Meaning}"));
            card.Children.Add(Ui.Centered(Ui.Text(parts, theme)));
        }

        return card;
    }

    private static StackPanel CreateWordWithSound(WordPresentation word, AppState app)
    {
        var written = Furigana.Create(word.Segments, app.Theme, word.DisplaySize(Ui.DisplaySize));
        written.CentersLines = true;
        var speaker = CharacterCardView.SpeakerButton(word.Reading, $"Play {word.Text}", app);

        return Ui.Column(6, Ui.Centered(written), Ui.Centered(speaker));
    }

    private static TextBlock CreateMeaning(string meaningText, Theme theme)
    {
        var meaning = Ui.Centered(Ui.Text(meaningText, theme, Ui.TitleSize));
        meaning.TextAlignment = TextAlignment.Center;
        meaning.FontWeight = FontWeights.SemiBold;

        return meaning;
    }

    private static StackPanel CreateExample(ExampleSentence example, Theme theme)
    {
        var sentence = Furigana.Create(example.Segments, theme, Ui.TitleSize);
        sentence.CentersLines = true;
        var translation = Ui.Centered(Ui.Muted(example.Translation, theme));
        translation.TextAlignment = TextAlignment.Center;

        return Ui.Column(6, sentence, translation);
    }
}
