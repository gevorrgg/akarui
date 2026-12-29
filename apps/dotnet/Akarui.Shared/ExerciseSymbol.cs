namespace Akarui.Shared;

/// <summary>Desktop symbol semantics are shared by shortcuts, exercise lists and session editors.
/// GTK and WinUI each own their native glyphs, sizing and tint.</summary>
public enum ExerciseSymbol
{
    Smart, Handwriting, Reading, Listening, Mix, Target, Difficult, Saved, Recognition, Writing,
    Vocabulary, Structure, Recall, Matching, Custom, Library,
}

public static class ExerciseSymbols
{
    public static ExerciseSymbol Session(string id) => id switch
    {
        "smart" => ExerciseSymbol.Smart,
        "writer" => ExerciseSymbol.Handwriting,
        "reader" => ExerciseSymbol.Reading,
        "listener" => ExerciseSymbol.Listening,
        "five-way" => ExerciseSymbol.Mix,
        "rescue" => ExerciseSymbol.Target,
        _ => ExerciseSymbol.Custom,
    };

    public static ExerciseSymbol For(string id) => id switch
    {
        "difficult" or "difficult-characters" or "difficult-words" => ExerciseSymbol.Difficult,
        "saved-characters" or "saved-words" => ExerciseSymbol.Saved,
        "match-pairs" or "kana-pairs" => ExerciseSymbol.Matching,
        "handwriting" or "trace" or "delayed-copy" or "kakitori" => ExerciseSymbol.Handwriting,
        "reading" or "on-choice" or "kun-choice" or "type-reading" or "reading-kanji" or "reading-in-word" or "okurigana" or "phonetic"
            or "read-kana-word" or "read-sentence" or "compound-reading" or "passage-hunt" => ExerciseSymbol.Reading,
        "listening" or "listen-kanji" or "listen-meaning" or "minimal-pair" or "listen-type" or "listen-sentence"
            or "listen-kana" or "listen-kana-word" => ExerciseSymbol.Listening,
        "recognition" or "characters" or "kanji-meaning" or "meaning-kanji" or "true-false" or "spot-kanji"
            or "flash" or "spot-lie" or "kana-romaji" or "romaji-kana" or "spot-kana" => ExerciseSymbol.Recognition,
        "writing" or "write-meaning" or "write-sound" or "write-kana-sound" or "write-in-japanese"
            or "missing-strokes" or "stroke-order" or "stroke-count" => ExerciseSymbol.Writing,
        "words" or "vocabulary" or "word-meaning" or "missing-kanji" or "type-word" or "build-word"
            or "sentence-cloze" or "everyday-word-meaning" or "everyday-word-recall" or "loanword-meaning"
            or "translate" or "word-sprint" => ExerciseSymbol.Vocabulary,
        "structure" or "radical" or "missing-part" or "assemble" or "find-part" => ExerciseSymbol.Structure,
        "recall" or "card-recall" or "type-meaning" or "type-romaji" or "complete-sentence" => ExerciseSymbol.Recall,
        _ => ExerciseSymbol.Library,
    };
}
