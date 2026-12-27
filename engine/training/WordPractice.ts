/** A Words session uses the standard step protocol but never awards a character review for a word answer. */
import type { ContentLibrary } from '../content/ContentLibrary.ts';
import type { Character, Script, Word } from '../content/types.ts';
import type { Learner } from '../core/Learner.ts';
import type { WordReview } from '../core/LearnedWords.ts';
import type { Rating } from '../core/memory.ts';
import type { Evaluation } from '../questions/types.ts';
import { CardsToShow } from './CardsToShow.ts';
import {
  choosePracticeWords, collectionWords, introductoryWord, requestedPracticeWords, reviewPriority, WORD_SKILLS, type PracticeWord, type WordSkill,
} from './practiceWords.ts';
import type { QuestionStep, SessionProgress, SessionResult, SessionStep } from './Session.ts';
import type { TrainingOptions } from './trainingOptions.ts';
import { canWriteWord, createWordStep, MODES, type WordMode } from './wordQuestions.ts';

interface Retry {
  target: PracticeWord;
  skill: WordSkill;
  after: number;
}

/** Reading previews the same set that Words can actually ask, including the single-script rule. */
export function eligiblePracticeWords(library: ContentLibrary, learner: Learner, words: string[]): string[] {
  return requestedPracticeWords(library, learner, words).map(candidate => candidate.word.text);
}

export class WordPractice {
  readonly results: SessionResult[] = [];
  readonly introducedCharacters: Character[] = [];
  readonly isKanaLessonBlockedByLimit = false;
  private activeScript: Script;
  private readonly options: TrainingOptions;
  private readonly count: number;
  private readonly focus: 'general' | 'listening' | 'collection';
  private readonly cards: CardsToShow;
  private readonly pool: PracticeWord[];
  private readonly retries: Retry[] = [];
  private readonly timesAsked = new Map<WordMode, number>();
  private readonly attempts = new Map<string, number>();
  private target?: PracticeWord;
  private nextTarget = 0;

  constructor(options: TrainingOptions, count: number, words?: string[], focus: WordPractice['focus'] = 'general') {
    this.focus = focus;
    const collection = focus === 'collection';
    this.options = options;
    this.cards = new CardsToShow(options.library, options.learner);
    this.pool = collection && words ? collectionWords(options, words, count) : choosePracticeWords(options, count, words);
    // A lone saved word needs one useful retrieval, not an entire session of identical prompts.
    this.count = collection ? Math.min(count, this.pool.length === 1 ? 1 : this.pool.length * 3) : count;
    this.activeScript = this.pool[0]?.script ?? options.learner.settings.study.script;
  }

  get script(): Script { return this.activeScript; }

  get introducedWords(): Word[] {
    return this.cards.introducedWords;
  }

  /** Each unseen word gets one card, even if the plan will ask about it several times. */
  get pendingIntroductions(): number {
    const unseen = this.pool.filter(target => !this.options.learner.isWordShown(target.word.text));
    return Math.min(unseen.length, this.count - this.results.length);
  }

  get progress(): SessionProgress {
    return { answeredCount: this.results.length, totalCount: this.pool.length ? this.count : this.results.length };
  }

  private get now(): number {
    return (this.options.getNow ?? Date.now)();
  }

  getNextStep(): SessionStep {
    this.cards.confirmCardOnScreen(this.now);
    if (!this.pool.length || this.results.length >= this.count) {
      return { kind: 'end' };
    }

    const previous = this.results.at(-1)?.wordText;
    const retry = this.retries.find(candidate => candidate.after <= this.results.length
      && (this.pool.length === 1 || candidate.target.word.text !== previous));
    if (retry) {
      this.retries.splice(this.retries.indexOf(retry), 1);
      return this.ask(retry.target, retry.skill);
    }

    if (!this.target) {
      this.target = this.pool[this.nextTarget++ % this.pool.length];
      if (this.pool.length > 1 && this.target.word.text === previous) {
        this.target = this.pool[this.nextTarget++ % this.pool.length];
      }
      this.activeScript = this.target.script;
      if (!this.options.learner.isWordShown(this.target.word.text)) {
        this.cards.addNew([], [introductoryWord(this.target, this.options.learner)]);
        return this.cards.showNext()!;
      }
    }

    const target = this.target;
    this.target = undefined;
    return this.ask(target);
  }

  /** A due or missed skill goes first; otherwise rotate skills and vary the form of each question. */
  private ask(target: PracticeWord, retry?: WordSkill): QuestionStep {
    const options = this.options;
    this.activeScript = target.script;
    const pool = this.pool.filter(candidate => candidate.script === target.script);
    const priority = (skill: WordSkill) => {
      const asked = this.attempts.get(skill + target.word.text) ?? 0;
      // A one-word drill ends after one question. Across visits, give the next untested
      // skill a turn rather than always starting again with a fresh meaning question.
      const untested = this.focus === 'collection' && !options.learner.getWordProgress(target.word.text)?.[skill];
      const need = untested ? 1 : reviewPriority(target, skill, options, this.now);
      return (skill === retry ? 100 : 0) + need - 2 * asked;
    };
    const skills = WORD_SKILLS.filter(skill => {
      if (skill === 'listening') return options.hasAudio;
      if (this.focus === 'listening') return false;
      if (skill === 'writing') return canWriteWord(options, target);
      return true;
    }).sort((first, second) => priority(second) - priority(first));

    for (const skill of skills) {
      const uses = (mode: WordMode) => this.timesAsked.get(mode) ?? 0;
      const modes = MODES[skill].toSorted((first, second) => uses(first) - uses(second));
      for (const mode of modes) {
        const step = createWordStep(options, { target, pool, skill, isRetry: retry !== undefined }, mode);
        if (step) {
          this.timesAsked.set(mode, uses(mode) + 1);
          return step;
        }
      }
    }

    // Typing a supported word's reading always works, even with just one word and no voice.
    throw new Error('No reading question for a supported word.');
  }

  recordAnswer(step: QuestionStep, evaluation: Evaluation, rating: Rating, milliseconds: number): void {
    const { exercise, question, isRetry } = step;
    const { symbol, skill, wordText, wordSkill } = question;
    const { learner } = this.options;
    const tested = wordSkill!;
    const review = (text: string, result: Rating): WordReview => ({
      text, tested, rating: result, evidence: exercise.evidence, isUnaided: exercise.answerMode === 'recall' && !evaluation.hasSeenReading,
    });

    // Each pair reports the result of that word only. Giving up returns no per-pair evaluations.
    const wordReviews = question.kind === 'pairing'
      ? question.pairs.map((pair, index) => review(pair.id, evaluation.characterResults[index]?.score === 1 ? 'good' : 'again'))
      : [review(wordText!, rating)];
    const missed = wordReviews.filter(answer => answer.rating === 'again');
    const isCorrect = rating !== 'again';
    learner.recordAnswer({
      exerciseId: exercise.id, reviews: [], wordReviews, isCorrect, milliseconds, answeredAt: this.now,
      traps: evaluation.traps, confusions: evaluation.confusions,
    }, () => 0);

    this.results.push({ symbol, skill, wordText, missedWordTexts: missed.map(answer => answer.text), exercise, isCorrect, isRetry });
    for (const answer of wordReviews) {
      const key = tested + answer.text;
      this.attempts.set(key, (this.attempts.get(key) ?? 0) + 1);
    }
    const spacing = learner.settings.study.questionsBeforeRetry;
    for (const answer of missed) {
      const target = this.pool.find(candidate => candidate.word.text === answer.text);
      if (target && spacing > 0 && !this.retries.some(retry => retry.target === target && retry.skill === tested)) {
        this.retries.push({ target, skill: tested, after: this.results.length + spacing });
      }
    }
  }

  markWordAsKnown(word: Word): void {
    this.options.learner.markWordAsKnown(word.text, this.now);
    if (this.target) {
      this.pool.splice(this.pool.indexOf(this.target), 1);
      this.nextTarget--;
      this.target = undefined;
    }
  }

  markAsKnown(): never {
    throw new Error('Words never introduces a character.');
  }
}
