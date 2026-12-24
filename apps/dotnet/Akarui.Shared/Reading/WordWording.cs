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

    /// <summary>
    /// The kind of word, and, when the text writes it differently from its dictionary form, how it is
    /// written there: "Verb · written here as 行った".
    /// </summary>
    public static string KindOfWord(ReadingVocabulary word, string writtenInText)
    {
        var kind = PartOfSpeechName(word.PartOfSpeech);
        var isWrittenDifferently = word.Lemma != writtenInText;

        return isWrittenDifferently ? $"{kind} · written here as {writtenInText}" : kind;
    }

    /// <summary>The English name of an IPADIC part of speech; a name not listed is kept as it is.</summary>
    public static string PartOfSpeechName(string ipadicName) => ipadicName switch
    {
        "名詞" => "Noun",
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
