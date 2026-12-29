namespace Akarui.Shared.Reading;

/// <summary>The lines Linux and Windows show about a word of a text and its kanji, worded once so both say the same.</summary>
public static class WordWording
{
    /// <summary>What the learner knows of a kanji: "New to you", "Learned", or "Learning · 40%".</summary>
    public static string Knowledge(ReaderProfile profile, string symbol)
    {
        if (!profile.Strengths.TryGetValue(symbol, out var strength))
        {
            return "New to you";
        }

        return profile.IsStrong(symbol) ? "Learned" : $"Learning · {(int)(strength * 100)}%";
    }

    /// <summary>The tapped form owns the heading and pronunciation. Only the secondary label and
    /// links to the course use the dictionary form. Older packs have no per-form pronunciation.</summary>
    public static (string? Reading, string Meaning, string Details) Describe(ReadingPiece piece, ReadingVocabulary? word)
    {
        var reading = piece.Pronunciation ?? (word is not null && piece.Text == word.Lemma ? word.Reading : null);
        var meaning = piece.Meaning ?? word?.Gloss;
        var details = new List<string>();
        if (word is not null && !string.IsNullOrWhiteSpace(word.PartOfSpeech))
        {
            details.Add(PartOfSpeechName(word.PartOfSpeech));
        }

        if (word is not null && word.Lemma != piece.Text)
        {
            details.Add($"Dictionary form: {word.Lemma}");
        }

        return (
            reading == piece.Text ? null : reading,
            string.IsNullOrWhiteSpace(meaning) ? "No offline translation is available for this word." : meaning,
            string.Join(" · ", details));
    }

    /// <summary>The English name of an IPADIC part of speech; a name not listed is kept as it is.</summary>
    public static string PartOfSpeechName(string ipadicName) => ipadicName switch
    {
        "名詞" => "Noun",
        "数詞" => "Number",
        "動詞" => "Verb",
        "形容詞" => "Adjective",
        "副詞" => "Adverb",
        "助詞" => "Particle",
        "助動詞" => "Auxiliary",
        "連体詞" => "Pre-noun adjectival",
        "接続詞" => "Conjunction",
        "感動詞" => "Interjection",
        "接頭詞" => "Prefix",
        "フィラー" => "Filler",
        _ => ipadicName,
    };
}
