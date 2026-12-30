/// One visual vocabulary for session profiles, exercise categories and individual drills.
enum ExerciseSymbol {
    static func name(for id: String) -> String {
        switch id {
        case "smart": "sparkles"
        #if os(iOS)
        case "characters": "character.ja"
        case "words": "character.book.closed.ja"
        case "handwriting": "pencil.tip"
        #else
        case "characters": "character.book.closed"
        case "words": "text.book.closed"
        case "handwriting": "pencil.and.scribble"
        #endif
        case "writer", "trace", "delayed-copy": "pencil.and.scribble"
        case "reading", "reader", "read-kana-word", "read-sentence", "reading-kanji",
             "reading-in-word", "on-choice", "kun-choice", "compound-reading", "okurigana": "book"
        case "listening", "listener", "listen-kana", "listen-kana-word", "listen-kanji",
             "listen-meaning", "listen-sentence", "minimal-pair", "listen-type": "headphones"
        case "five-way": "shuffle"
        case "rescue": "scope"
        case "difficult", "difficult-characters", "difficult-words", "marked-characters", "missed-characters": "flag"
        case "saved-characters", "saved-words": "bookmark"
        case "recognition", "kanji-meaning", "meaning-kanji", "spot-kana", "spot-kanji",
             "kana-romaji", "romaji-kana", "spot-lie": "eye"
        case "writing", "write-meaning", "write-sound", "write-in-japanese", "write-kana-sound", "kakitori",
             "missing-strokes", "stroke-order", "stroke-count": "pencil"
        case "vocabulary", "word-meaning", "everyday-word-meaning", "loanword-meaning": "text.book.closed"
        case "structure", "radical", "missing-part", "assemble", "find-part", "build-word", "missing-kanji": "square.grid.2x2"
        case "recall", "card-recall", "everyday-word-recall", "complete-sentence", "sentence-cloze": "brain.head.profile"
        case "match-pairs", "kana-pairs", "matching": "link"
        case "true-false": "checkmark.circle"
        case "type-reading", "type-romaji", "type-meaning", "type-word": "keyboard"
        case "translate": "globe"
        case "flash": "bolt"
        case "passage-hunt": "text.magnifyingglass"
        case "phonetic": "waveform"
        case "word-sprint": "timer"
        default: "slider.horizontal.3"
        }
    }
}
