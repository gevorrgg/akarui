/** The ungraded part of a vocabulary lesson. Only the confirmed card writes a first exposure. */
import { isPassed } from '../questions/evaluateAnswer.ts';
import type { Evaluation } from '../questions/types.ts';
import type { CardsToShow } from './CardsToShow.ts';
import { introductoryWord, isStandaloneKanji, type PracticeWord } from './practiceWords.ts';
import type { QuestionStep, SessionStep } from './Session.ts';
import type { TrainingOptions } from './trainingOptions.ts';
import { createWordStep } from './wordQuestions.ts';

export class WordIntroductionRound {
  private readonly options: TrainingOptions;
  private readonly waiting: PracticeWord[];
  private readonly seen: PracticeWord[] = [];
  private readonly boards: QuestionStep[] = [];
  private current?: PracticeWord;
  private reminder = false;
  private mixed = false;
  private checking = false;
  private declined = false;

  constructor(options: TrainingOptions, pool: PracticeWord[]) {
    this.options = { ...options, random: options.random.fork() };
    this.waiting = pool.filter(target => !options.learner.isWordShown(target.word.text));
  }

  get pending(): number {
    const remaining = [...this.seen, ...this.waiting, ...(this.current ? [this.current] : [])];
    const mixes = this.mixed ? this.boards.length : this.matchingGroups(remaining).length;
    return this.waiting.length * 2 + (this.current && !this.checking ? 2 : 0) + mixes;
  }

  /** Count and build the very same boards. Isolated signs get a reading
   * check, not a second character-to-meaning match disguised as vocabulary.
   */
  private matchingGroups(words: PracticeWord[]): PracticeWord[][] {
    const contextual = words.filter(target => !isStandaloneKanji(target));
    return [...new Set(contextual.map(target => target.script))]
      .map(script => contextual.filter(target => target.script === script))
      .filter(pool => pool.length > 1);
  }

  skip(): void {
    this.current = undefined;
    this.declined = false;
    this.checking = false;
    this.reminder = false;
  }

  /** A miss reopens only that card. The next ungraded check cannot write to FSRS. */
  record(step: QuestionStep, evaluation: Evaluation, hasGivenUp: boolean): void {
    if (step.introductionCheck !== 'single') return;
    this.checking = false;
    // Match the character flow: repeat after every miss, but allow two deliberate skips.
    if (!isPassed(evaluation) && !(hasGivenUp && this.declined)) {
      this.declined = hasGivenUp;
      this.reminder = true;
    } else if (this.current) {
      this.seen.push(this.current);
      this.skip();
    }
  }

  next(cards: CardsToShow): SessionStep | undefined {
    const { learner } = this.options;
    // Non-interactive callers can skip a check. Never treat that as a correct graded answer.
    if (this.checking) this.skip();
    if (this.current && !this.reminder) {
      this.checking = true;
      const target = this.current;
      const pool = [...this.seen.filter(candidate => candidate.script === target.script), target];
      const task = { target, pool, isRetry: false, skill: 'meaning' as const };
      const check = (isStandaloneKanji(target) ? null : createWordStep(this.options, task, 'meaning'))
        ?? createWordStep(this.options, task, 'restore')
        ?? createWordStep(this.options, { ...task, skill: 'reading' }, 'type')!;
      return { ...check, introductionCheck: 'single' };
    }
    if (this.reminder && this.current) {
      this.reminder = false;
      return { kind: 'word-introduction', word: introductoryWord(this.current, learner), repeatsCheck: true };
    }
    this.current = this.waiting.shift();
    if (this.current) {
      cards.addNew([], [introductoryWord(this.current, learner)]);
      return cards.showNext()!;
    }
    if (!this.mixed) {
      this.mixed = true;
      for (const pool of this.matchingGroups(this.seen)) {
        const task = { target: pool[0], pool, skill: 'meaning' as const, isRetry: false };
        const board = createWordStep(this.options, task, 'pair')
          ?? createWordStep(this.options, { ...task, skill: 'reading' }, 'type')!;
        this.boards.push({ ...board, introductionCheck: 'mix' });
      }
    }
    return this.boards.shift();
  }
}
