export type Script = 'kanji' | 'hiragana' | 'katakana';

/** 5 to 1 are JLPT levels. 0 holds kanji beyond the JLPT lists. */
export type KanjiLevel = 5 | 4 | 3 | 2 | 1 | 0;

export type KanaGroup = 'basic' | 'voiced' | 'combined';

/** A component of a kanji together with the strokes that draw it. */
export interface KanjiPart {
  component: string;
  strokeIndexes: number[];
}

/** One learnable symbol: a kanji or a kana. Kana leave the kanji-only fields empty. */
export interface Character {
  symbol: string;
  script: Script;
  meanings: string[];
  onReadings: string[];
  /** Okurigana follow a dot: "た.べる". */
  kunReadings: string[];
  /** Readings that do not occur in common vocabulary. Shown on request, never quizzed. */
  rareOnReadings: string[];
  rareKunReadings: string[];
  /** Which of the two to introduce the character with, where a rule would choose badly. */
  leadingReading?: 'on' | 'kun';
  strokeCount: number;
  similar: string[];
  wordTexts: string[];
  /** Kanji only. */
  level: KanjiLevel;
  schoolGrade: number;
  frequencyRank: number;
  radical: string;
  components: string[];
  parts: KanjiPart[];
  phoneticComponent: string;
  /** Kana only. */
  romaji: string;
  kanaGroup: KanaGroup;
}

export type ReadingKind = 'on' | 'kun';

export type WordClass = 'noun' | 'verb' | 'adjective';

export interface ExampleSentence {
  /** Furigana markup with the word in brackets: "[{食|た}べる]". */
  markup: string;
  translation: string;
}

export interface Word {
  text: string;
  reading: string;
  /** Other current pronunciations of this spelling and sense, never unrelated homophones. */
  otherReadings?: string[];
  meanings: string[];
  /** Furigana markup: "{食|た}べる". */
  markup: string;
  wordClass: WordClass;
  /** Which reading each kanji uses in this word. */
  kanjiReadings: Record<string, { kind: ReadingKind; reading: string }>;
  sentences: ExampleSentence[];
}

export interface KanjiLevelFile {
  characters: Character[];
  strokes: Record<string, string[]>;
  words: Word[];
}

export interface KanaFile {
  characters: Character[];
  strokes: Record<string, string[]>;
  words: Word[];
}

/** Everyday words written in kana, in the order to learn them. */
export interface EverydayWordsFile {
  words: Word[];
}

/** A few kanji with something in common. The lessons in their order are the learning plan; each kanji is in exactly one. */
export interface Lesson {
  id: string;
  level: KanjiLevel;
  name: string;
  /** In the order they are introduced. */
  symbols: string;
  /** The id of a topic in deckTopics.ts, when the lesson was made from one. */
  topic: string | null;
}

export interface IndexFile {
  /** Compact spellings for coverage, so opening Progress need not parse every dictionary entry. */
  wordSpellings?: string[];
  /** Optional lazy lookup table generated with the lesson order. */
  characterSearchFile?: string;
  wordSearchFile?: string;
  /** Extra JMdict entries for explicit lookups, not part of the course or its coverage. */
  dictionaryFile?: string;
  componentNames: Record<string, string>;
  /** Every kanji of each level in the order of the lessons, so that levels are known before their content is loaded. */
  symbolsByLevel: Record<KanjiLevel, string>;
  /** Lengths in course order. Older packages can still resolve the same groups from decks.json. */
  kanjiLessonSizes?: number[];
}

/** Compact dictionary card. Spelling is the persistent word ID, just as in the course. */
export type DictionaryRow = [
  text: string, reading: string, romaji: string, meanings: string[], wordClass: WordClass, markup: string, otherReadings?: string[],
];

/** A simpler character or radical inside a kanji. */
export interface KanjiPartName {
  symbol: string;
  /** Empty when the part has no meaning of its own to tell. */
  name: string;
}

/** The simpler parts a kanji is made of, and how they lead to its meaning. */
export interface KanjiBreakdown {
  parts: KanjiPartName[];
  /** A sentence that joins the parts, and which of them has the same reading. May be empty. */
  explanation: string;
}

export interface BreakdownsFile {
  breakdowns: Record<string, KanjiBreakdown>;
}

/** One shape of a picture, as SVG path data in the 109 by 109 box of the strokes. */
export interface PictureShape {
  path: string;
  /** Filled with a soft colour and outlined; otherwise only drawn as a line. */
  isFilled: boolean;
}

/** A drawing that helps to remember a simple kanji, made to lie under its strokes. */
export interface KanjiPicture {
  /** What the picture shows, in one short sentence. */
  hint: string;
  /** Later shapes cover earlier ones. */
  shapes: PictureShape[];
}

export interface PicturesFile {
  pictures: Record<string, KanjiPicture>;
}
