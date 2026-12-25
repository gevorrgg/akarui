/** The words the learner has been shown, and how well each can be read. Part of the learner's progress. */
import { toDayKey } from './dates.ts';
import type { WordProgress } from './learnerData.ts';
import { updateMemory, type Memory, type Rating } from './memory.ts';

/** How an answer showed that a word can be read. */
export interface WordReview {
  text: string;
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
    this.save({ text, shownAt: now, reading: null, unaidedDayCount: 0, lastUnaidedDay: '' });
  }

  markAsKnown(text: string, reading: Memory, now: number): void {
    const shownAt = this.find(text)?.shownAt ?? now;
    this.save({ text, shownAt, reading, unaidedDayCount: 1, lastUnaidedDay: toDayKey(now) });
  }

  /** @param review Its evidence is already adjusted for a miss. */
  review({ text, rating, evidence, isUnaided }: WordReview, exerciseId: string, answeredAt: number): void {
    const progress = this.find(text);

    if (!progress) {
      return;
    }

    const reading = updateMemory(progress.reading ?? undefined, { rating, reviewedAt: answeredAt, evidence, isUnaided, exerciseId });
    const today = toDayKey(answeredAt);
    const isFirstUnaidedSuccessToday = rating !== 'again' && isUnaided && progress.lastUnaidedDay !== today;

    this.save({
      ...progress,
      reading,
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
