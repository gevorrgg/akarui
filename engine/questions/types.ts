import type { FuriganaSegment } from '../content/furiganaMarkup.ts';
import type { WordReview } from '../core/LearnedWords.ts';
import type { DrawingComparison } from '../core/strokeMatching.ts';
import type { Skill } from '../core/skills.ts';

/** A row of the kanji card. */
export type CardRow = 'meaning' | 'on' | 'kun';

/** What the learner sees or hears before answering. */
export type Prompt =
  | { kind: 'card'; symbol: string; askedRow: CardRow | null; showsRows: boolean }
  | { kind: 'text'; text: string; isJapanese?: boolean; note?: string }
  | { kind: 'pair'; symbol: string; text: string }
  | { kind: 'flash'; symbol: string; visibleMilliseconds: number }
  | { kind: 'audio'; speech: string; wordText?: string; hiddenKanji?: string; note?: string }
  | { kind: 'word'; wordText: string; highlight?: string; blank?: string; asKana?: string; showsReading?: boolean; showsKanjiMeanings?: boolean; note?: string }
  | { kind: 'sentence'; segments: FuriganaSegment[]; translation: string; target: 'hidden' | 'marked'; hidesTranslation?: boolean; note?: string }
  | { kind: 'partial-kanji'; symbol: string; hiddenStrokes: number[]; note: string }
  | { kind: 'family'; symbol: string; relatives: string[] };

export type Trap =
  | 'long-vowel' | 'voicing' | 'double-consonant' | 'glide'
  | 'look-alike' | 'on-kun' | 'stroke-order' | 'stroke-direction' | 'okurigana';

export interface AnswerOption {
  value: string;
  label: string;
  /** Shown once the question has been answered. */
  explanation?: string;
  style: 'text' | 'character' | 'word' | 'kana';
  /** The character this option stands for, to learn which ones get confused. */
  symbol?: string;
  trap?: Trap;
}

interface QuestionBase {
  symbol: string;
  skill: Skill;
  instruction: string;
  /** Spoken after answering, or as the question itself in listening exercises. */
  speech?: string;
  /** The sound gives nothing away, so it plays as soon as the question appears. */
  opensWithSpeech?: boolean;
  wordText?: string;
  /** In Words, the target is the word itself, not the character used as its anchor. */
  wordSkill?: WordReview['tested'];
  /** The question is about a common kana word, not about the character in `symbol`. */
  isAboutEverydayWord?: boolean;
  /** Shown with the result. */
  note?: string;
}

export interface ChoiceQuestion extends QuestionBase {
  kind: 'choice';
  prompt: Prompt;
  /** Exactly four distinct options, one of which matches the solution. */
  options: AnswerOption[];
  solution: string;
  layout: 'list' | 'grid';
  timeLimitSeconds?: number;
  revealedPrompt?: Prompt;
}

export interface SelectionQuestion extends QuestionBase {
  kind: 'selection';
  prompt: Prompt;
  options: AnswerOption[];
  solutions: string[];
}

export interface TypingQuestion extends QuestionBase {
  kind: 'typing';
  prompt: Prompt;
  input: 'kana' | 'meaning' | 'number' | 'romaji';
  solution: string;
  alsoAccepted: string[];
  /** Right for the character, but not what was asked. */
  wrongKind?: { answers: string[]; note: string };
  synonyms?: string[];
}

export interface DrawingQuestion extends QuestionBase {
  kind: 'drawing';
  prompt: Prompt;
  guidance: 'trace' | 'none';
  studyMilliseconds?: number;
  strokesToDraw?: number[];
  /** 0 to 1: how demanding to be. */
  difficulty: number;
}

/** A part of a word to write: a kanji to draw, or kana that already stand in their place. */
export interface WordPart {
  text: string;
  isDrawn: boolean;
}

/** A whole word written by hand, one kanji after another. */
export interface WordDrawingQuestion extends QuestionBase {
  kind: 'word-drawing';
  /** What the word means in English. */
  meaning: string;
  /** A sentence with a gap for the word, and its translation. */
  prompt: Prompt;
  parts: WordPart[];
  /** Shown on request, for less credit. */
  reading: string;
  /** 0 to 1: how demanding to be. */
  difficulty: number;
}

export interface StrokeOrderQuestion extends QuestionBase {
  kind: 'stroke-order';
  shownOrder: number[];
  swappedStrokes: [number, number];
}

export interface PairingQuestion extends QuestionBase {
  kind: 'pairing';
  pairs: { id: string; symbol: string; left: string; right: string }[];
  leftOrder: string[];
  rightOrder: string[];
  leftIsMarkup: boolean;
  showsReadings: boolean;
  rightIsJapanese: boolean;
}

export interface TilesQuestion extends QuestionBase {
  kind: 'tiles';
  prompt: Prompt;
  tiles: string[];
  solution: string[];
  orderMatters: boolean;
  showsComponentNames: boolean;
}

export interface CardRecallQuestion extends QuestionBase {
  kind: 'card-recall';
  rows: CardRow[];
}

export interface ProofreadingQuestion extends QuestionBase {
  kind: 'proofreading';
  rows: { row: CardRow; text: string }[];
  falseRow: CardRow | null;
  correctText: string;
}

export interface PassageQuestion extends QuestionBase {
  kind: 'passage';
  lines: { segments: FuriganaSegment[]; translation: string }[];
  goals: { symbol: string; meaning: string }[];
}

export interface WordSprintQuestion extends QuestionBase {
  kind: 'word-sprint';
  goalCount: number;
  timeLimitSeconds: number;
  acceptedWords: { text: string; reading: string; meaning: string }[];
}

export type Question =
  | ChoiceQuestion | SelectionQuestion | TypingQuestion | DrawingQuestion | WordDrawingQuestion | StrokeOrderQuestion | PairingQuestion
  | TilesQuestion | CardRecallQuestion | ProofreadingQuestion | PassageQuestion | WordSprintQuestion;

/** The result of drawing stroke by stroke, with feedback along the way. */
export interface GuidedDrawing {
  kind: 'guided';
  strokeCount: number;
  missCount: number;
  hintCount: number;
  outOfOrderCount: number;
  reversedCount: number;
}

export interface UnguidedDrawing {
  kind: 'unguided';
  hintCount: number;
  comparison: DrawingComparison;
}

export interface AnswerByKind {
  choice: string | null;
  selection: string[];
  typing: string;
  drawing: GuidedDrawing | UnguidedDrawing;
  /** One drawing for each drawn part, in order. */
  'word-drawing': { drawings: (GuidedDrawing | UnguidedDrawing)[]; hasSeenReading: boolean };
  'stroke-order': number;
  pairing: { mistakenIds: string[]; mistakenAnswers?: Record<string, string> };
  tiles: string[];
  'card-recall': Partial<Record<CardRow, boolean>>;
  proofreading: CardRow | 'none';
  passage: Record<string, string>;
  'word-sprint': string[];
}

export type Answer = AnswerByKind[Question['kind']];

export interface CharacterResult {
  symbol: string;
  skill: Skill;
  score: number;
}

export interface Evaluation {
  /** 0 to 1. */
  score: number;
  /** A word written after revealing its reading is not unaided recall. */
  hasSeenReading?: boolean;
  /** Used only to distinguish assisted practice from independent course attempts. */
  usedDrawingHint?: boolean;
  traps: Trap[];
  /** Which character was mistaken for which. */
  confusions: { expected: string; given: string }[];
  note: string;
  /** For exercises that test several characters or rows at once. */
  characterResults: CharacterResult[];
}

export const PASSING_SCORE = 0.6;
