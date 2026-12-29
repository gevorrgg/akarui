/** The records that pass between the steps of the reading library build. */

/** AKARUI's scale: 6 kana only, 5 to 1 the JLPT levels, 0 beyond N1. The same numbers as kanji levels. */
export type ReadingLevel = 6 | 5 | 4 | 3 | 2 | 1 | 0;

export const LEVEL_NAMES: Record<ReadingLevel, string> = {
  6: 'Beginner', 5: 'N5', 4: 'N4', 3: 'N3', 2: 'N2', 1: 'N1', 0: 'Advanced',
};

export type ContentOrigin = 'public-domain' | 'open-licence' | 'original' | 'verified-other';

export interface Contributor {
  name: string;
  nameReading?: string;
  role: 'author' | 'translator' | 'editor' | 'other';
  born?: string;
  died?: string;
}

/** A text as a source adapter delivers it: cleaned, normalised, with its provenance. */
export interface SourceText {
  /** Stable across rebuilds: "<source>:<identifier in the source>". Reading history keys on it. */
  uid: string;
  sourceId: string;
  sourceReference: string;
  sourceUrl: string;
  title: string;
  titleReading?: string;
  subtitle?: string;
  titleEnglish?: string;
  contributors: Contributor[];
  origin: ContentOrigin;
  licence: string;
  licenceUrl?: string;
  attribution: string;
  /** The edition, first publication and similar, as the source gives them. */
  publication: Record<string, string>;
  processingNotes: string[];
  paragraphs: string[];
  headingIndexes: number[];
  /** Readings the source itself gives (ruby), offsets into paragraphs.join('\n'). */
  sourceRuby: { start: number; length: number; reading: string }[];
  /** A level the source states, e.g. a graded reader's own level. Never inferred. */
  sourceLevel?: string;
  /** The level AKARUI wrote or assigned the text for, separate from the estimate. */
  assignedLevel?: ReadingLevel;
  /** Subject classification given by the source (NDC for Aozora Bunko). */
  sourceClassification?: string;
  /** Categories the source or its author states. */
  statedCategories: string[];
  tags: string[];
  translation?: string;
  alignments?: { start: number; end: number; translation: string; sentence: boolean }[];
  /** When the source last changed this text, to notice updates. */
  sourceRevision: string;
}

export type FuriganaConfidence = 'source' | 'dictionary' | 'analyzer';

export interface Ruby {
  start: number;
  length: number;
  reading: string;
  confidence: FuriganaConfidence;
}

export interface VocabularyKey {
  lemma: string;
  /** Hiragana; katakana words keep katakana. Null when nothing could confirm it. */
  reading: string | null;
  partOfSpeech: string;
}

export interface Token {
  start: number;
  length: number;
  /** Null for punctuation, spaces and symbols. */
  vocabulary: VocabularyKey | null;
  isContentWord: boolean;
  /** The occurrence, not the lemma used for history and practice. */
  pronunciation?: string;
  romaji?: string;
  meaning?: string;
  /** Furigana of this word alone, offsets within it; null when it needs none or has none confirmed. */
  ruby: { offset: number; length: number; reading: string }[] | null;
  rubyConfidence: FuriganaConfidence | null;
}

export interface AnalyzedText {
  uid: string;
  contentHash: string;
  body: string;
  paragraphs: { start: number; length: number; isHeading: boolean }[];
  sentences: { start: number; length: number }[];
  tokens: Token[];
  /** Furigana that is not one word's: the source's own, and number compounds over several words. */
  ruby: Ruby[];
  kanjiCounts: Record<string, number>;
  statistics: {
    characters: number;
    japaneseCharacters: number;
    kanjiCharacters: number;
    kanaOnlyShare: number;
    averageSentenceLength: number;
    longSentenceShare: number;
    contentTokens: number;
    unknownWordShare: number;
    rareWordShare: number;
    grammar: { elementary: number; intermediate: number; literary: number };
    furiganaBySource: Record<FuriganaConfidence, number>;
    /** Kanji in words whose reading could not be confirmed, so they carry no furigana. */
    unreadKanji: number;
  };
}
