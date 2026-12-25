/** The words the learner has been shown, and how well each can be read. Part of the learner's progress. */
import { toDayKey } from './dates.ts';
import type { WordProgress } from './learnerData.ts';
import { updateMemory, type Memory, type Rating } from './memory.ts';

/** So many right answers make a word learned, and each miss asks for one more… */
export const ANSWERS_TO_LEARN_WORD = 20;
/** …up to this many. */
export const MOST_ANSWERS_TO_LEARN_WORD = 30;

/** Whether the word was answered right often enough, whatever kinds of question asked for it. */
export function isWordLearned({ rightAnswerCount, reading, meaning }: WordProgress): boolean {
  const missCount = (reading?.lapseCount ?? 0) + (meaning?.lapseCount ?? 0);

  return rightAnswerCount >= Math.min(MOST_ANSWERS_TO_LEARN_WORD, ANSWERS_TO_LEARN_WORD + missCount);
}

/** What an answer to a question about a word showed. */
export interface WordReview {
  text: string;
  /** What the question tested. Null when it only used the word, for example to write one of its kanji. */
  tested: 'reading' | 'meaning' | null;
  rating: Rating;
  evidence: number;
  isUnaided: boolean;
}

export interface WordStorage {
  saveWord(progress: WordProgress): void;
  deleteWord(text: string): void;
}

export class LearnedWords {
  private readonly storage: WordStorage;
  private readonly progressByText: Map<string, WordProgress>;
  /** Finds the words of a character without looking through all of them. */
  private textsByLetter = new Map<string, string[]>();

  constructor(storage: WordStorage, progressByText: Map<string, WordProgress>) {
    this.storage = storage;
    this.progressByText = progressByText;
    this.indexEverything();
  }

  get texts(): string[] {
    return [...this.progressByText.keys()];
  }

  get all(): WordProgress[] {
    return [...this.progressByText.values()];
  }

  find(text: string): WordProgress | undefined {
    return this.progressByText.get(text);
  }

  listWith(symbol: string): WordProgress[] {
    const texts = this.textsByLetter.get([...symbol][0]) ?? [];

    return texts.filter(text => text.includes(symbol)).flatMap(text => this.progressByText.get(text) ?? []);
  }

  show(text: string, now: number): void {
    this.save({ text, shownAt: now, reading: null, meaning: null, rightAnswerCount: 0, unaidedDayCount: 0, lastUnaidedDay: '' });
  }

  markAsKnown(text: string, memory: Memory, now: number): void {
    const shownAt = this.find(text)?.shownAt ?? now;
    const memories = { reading: memory, meaning: memory };
    this.save({ text, shownAt, ...memories, rightAnswerCount: ANSWERS_TO_LEARN_WORD, unaidedDayCount: 1, lastUnaidedDay: toDayKey(now) });
  }

  /** @param review Its evidence is already adjusted for a miss. */
  review({ text, tested, rating, evidence, isUnaided }: WordReview, exerciseId: string, answeredAt: number): void {
    const progress = this.find(text);

    if (!progress) {
      return;
    }

    const isRight = rating !== 'again';
    const rightAnswerCount = progress.rightAnswerCount + (isRight ? 1 : 0);

    if (tested === null) {
      this.save({ ...progress, rightAnswerCount });

      return;
    }

    const memory = updateMemory(progress[tested] ?? undefined, { rating, reviewedAt: answeredAt, evidence, isUnaided, exerciseId });
    const today = toDayKey(answeredAt);
    const isFirstUnaidedSuccessToday = isRight && isUnaided && progress.lastUnaidedDay !== today;

    this.save({
      ...progress,
      rightAnswerCount,
      [tested]: memory,
      unaidedDayCount: progress.unaidedDayCount + (isFirstUnaidedSuccessToday ? 1 : 0),
      lastUnaidedDay: isFirstUnaidedSuccessToday ? today : progress.lastUnaidedDay,
    });
  }

  /** @param isStillNeeded Whether the learner still knows a character of the word. */
  forgetWordsWith(symbol: string, isStillNeeded: (text: string) => boolean): void {
    const forgottenWords = this.listWith(symbol).filter(({ text }) => !isStillNeeded(text));

    for (const { text } of forgottenWords) {
      this.progressByText.delete(text);
      this.storage.deleteWord(text);
    }

    this.indexEverything();
  }

  /** Takes over the words of a backup. They are already saved. */
  replaceAll(words: WordProgress[]): void {
    this.progressByText.clear();
    words.forEach(progress => this.progressByText.set(progress.text, progress));
    this.indexEverything();
  }

  private save(progress: WordProgress): void {
    if (!this.progressByText.has(progress.text)) {
      this.index(progress.text);
    }

    this.progressByText.set(progress.text, progress);
    this.storage.saveWord(progress);
  }

  private indexEverything(): void {
    this.textsByLetter = new Map();
    this.texts.forEach(text => this.index(text));
  }

  private index(text: string): void {
    for (const letter of new Set(text)) {
      this.textsByLetter.set(letter, [...this.textsByLetter.get(letter) ?? [], text]);
    }
  }
}
