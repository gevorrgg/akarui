/** The cards of a session: which come next, and which the learner has really looked at. */
import type { ContentLibrary } from '../content/ContentLibrary.ts';
import type { Character, Word } from '../content/types.ts';
import type { Learner } from '../core/Learner.ts';
import type { Question } from '../questions/types.ts';
import { wasEverRight } from './learningPlan.ts';
import { listSymbolsInWord } from './wordSymbols.ts';

export interface IntroductionStep {
  kind: 'introduction';
  character: Character;
  /** The quick check brought this card back; it has already been pronounced. */
  repeatsCheck?: boolean;
}

export interface WordIntroductionStep {
  kind: 'word-introduction';
  repeatsCheck?: boolean;
  word: Word;
}

export type CardStep = IntroductionStep | WordIntroductionStep;

export class CardsToShow {
  /** Met for the first time in this session. */
  readonly introducedCharacters: Character[] = [];
  readonly introducedWords: Word[] = [];
  private readonly library: ContentLibrary;
  private readonly learner: Learner;
  private waitingCards: CardStep[] = [];
  private cardOnScreen: CardStep | null = null;
  /** Whose cards the learner went on from in this session. Kept apart, as 一 is both a character and a word. */
  private readonly seenSymbols = new Set<string>();
  private readonly seenWordTexts = new Set<string>();

  constructor(library: ContentLibrary, learner: Learner) {
    this.library = library;
    this.learner = learner;
  }

  /** Put a missed card before the rest of the row without counting another introduction. */
  repeatCharacter(character: Character): void {
    this.waitingCards.unshift({ kind: 'introduction', character, repeatsCheck: true });
  }

  /** A card remains part of the remaining work until the learner confirms it. */
  get unconfirmed(): readonly CardStep[] {
    return this.cardOnScreen ? [this.cardOnScreen, ...this.waitingCards] : this.waitingCards;
  }

  addNew(characters: Character[], words: Word[]): void {
    this.waitingCards.push(
      ...characters.map((character): CardStep => ({ kind: 'introduction', character })),
      ...words.map((word): CardStep => ({ kind: 'word-introduction', word })),
    );
  }

  /**
   * Adds the cards a question needs once more: of what counts as shown but was never answered right. The
   * learner may have closed the session on that card, or has not taken it in yet.
   */
  addUnlearnedCardsFor(question: Question): void {
    const word = question.wordText === undefined ? undefined : this.library.findWord(question.wordText);

    if (word && question.isAboutEverydayWord) {
      const wasEverKnown = wasEverRight(this.learner.getWordProgress(word.text)?.meaning);
      this.addNew([], wasEverKnown || this.seenWordTexts.has(word.text) ? [] : [word]);

      return;
    }

    const symbols = new Set([question.symbol, ...listOtherAnswerSymbols(question), ...(word ? listSymbolsInWord(this.library, word) : [])]);
    const isUnlearned = (symbol: string) => this.isUnlearnedCharacter(symbol) || (symbol === question.symbol && this.asksForUnlearnedReading(question));
    const characters = [...symbols].filter(isUnlearned).map(symbol => this.library.get(symbol));
    const words = word && this.isUnlearnedWord(word.text) ? [word] : [];

    this.addNew(characters, words);
  }

  private isUnlearnedCharacter(symbol: string): boolean {
    const progress = this.learner.getProgress(symbol);

    return progress !== undefined && !Object.values(progress.memories).some(wasEverRight) && !this.seenSymbols.has(symbol);
  }

  /** A reading asked on its own for the first time was last seen on the card, which may be days ago. */
  private asksForUnlearnedReading({ symbol, skill, wordText }: Question): boolean {
    const isReading = skill === 'onyomi' || skill === 'kunyomi';

    return isReading && wordText === undefined && !wasEverRight(this.learner.getMemory(symbol, skill)) && !this.seenSymbols.has(symbol);
  }

  private isUnlearnedWord(text: string): boolean {
    const progress = this.learner.getWordProgress(text);

    return progress !== undefined && !wasEverRight(progress.reading) && !this.seenWordTexts.has(text);
  }

  showNext(): CardStep | null {
    this.cardOnScreen = this.waitingCards.shift() ?? null;

    return this.cardOnScreen;
  }

  /**
   * The learner went on from the card on the screen, so it counts as shown from now on. A card the
   * session was closed on does not: it may have been on the screen for only a moment.
   *
   * @returns That card, or null when there was none.
   */
  confirmCardOnScreen(now: number): CardStep | null {
    const card = this.cardOnScreen;
    this.cardOnScreen = null;

    if (card?.kind === 'introduction') {
      this.confirmCharacter(card.character, now);
    } else if (card?.kind === 'word-introduction') {
      this.confirmWord(card.word, now);
    }

    return card;
  }

  private confirmCharacter(character: Character, now: number): void {
    this.seenSymbols.add(character.symbol);

    if (!this.learner.isIntroduced(character.symbol)) {
      this.learner.introduce(character.symbol, now);
      this.introducedCharacters.push(character);
    }
  }

  private confirmWord(word: Word, now: number): void {
    this.seenWordTexts.add(word.text);

    if (!this.learner.isWordShown(word.text)) {
      this.learner.showWord(word.text, now);
      this.introducedWords.push(word);
    }
  }
}

/** The characters asked about besides the main one. */
function listOtherAnswerSymbols(question: Question): string[] {
  switch (question.kind) {
    case 'pairing': return question.pairs.map(({ symbol }) => symbol);
    case 'selection': return question.solutions;
    case 'passage': return question.goals.map(({ symbol }) => symbol);
    default: return [];
  }
}
