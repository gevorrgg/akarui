using Akarui.Linux.Services;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Controls;

/// <summary>The card of a new word: the word with its reading above it, its sound, its meaning and an example.</summary>
public static class WordCardView
{
    private const double WordSize = 40;

    public static Gtk.Box Create(WordPresentation word, AppState app)
    {
        var card = Ui.Column(app.Theme.Gap, CreateWordWithSound(word, app), Ui.Centered(Ui.Text(word.Meaning, "title-text")));

        if (word.Example is ExampleSentence example)
        {
            card.Append(Ui.Divider());
            card.Append(CreateExample(example, app.Theme));
        }

        if (word.Kanji is { Count: > 0 } kanji)
        {
            var parts = string.Join("   ·   ", kanji.Select(part => $"{part.Symbol}  {part.Meaning}"));
            card.Append(Ui.Centered(Ui.Text(parts)));
        }

        return card;
    }

    private static Gtk.Box CreateWordWithSound(WordPresentation word, AppState app)
    {
        var written = Furigana.Create(word.Segments, app.Theme, word.DisplaySize(WordSize));
        written.SetHalign(Gtk.Align.Center);
        var speaker = CharacterCardView.SpeakerButton(word.Reading, $"Play {word.Text}", app);
        speaker.SetHalign(Gtk.Align.Center);

        return Ui.Column(6, written, speaker);
    }

    private static Gtk.Box CreateExample(ExampleSentence example, Theme theme)
    {
        var sentence = Furigana.Create(example.Segments, theme, Ui.TitleSize, wraps: true);

        return Ui.Column(6, sentence, Ui.Centered(Ui.Muted(example.Translation)));
    }
}
