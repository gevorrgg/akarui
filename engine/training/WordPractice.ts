/** A Words session uses the standard step protocol but never awards a character review for a word answer. */
import type { ContentLibrary } from '../content/ContentLibrary.ts';
import type { Character, Script, Word } from '../content/types.ts';
import type { Learner } from '../core/Learner.ts';
import type { WordReview } from '../core/LearnedWords.ts';
import type { Rating } from '../core/memory.ts';
import type { Evaluation } from '../questions/types.ts';
import { WordIntroductionRound } from './WordIntroductionRound.ts';
import { CardsToShow } from './CardsToShow.ts';
import {
  asPracticeWord, choosePracticeWords, collectionWords, isStandaloneKanji, requestedPracticeWords, reviewPriority, WORD_SKILLS, type PracticeWord, type WordSkill,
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
  private count: number;
  private readonly focus: 'general' | 'listening' | 'collection' | 'course' | 'lesson';
  private readonly cards: CardsToShow;
  private readonly pool: PracticeWord[];
  private retries: Retry[] = [];
  private readonly timesAsked = new Map<WordMode, number>();
  private readonly attempts = new Map<string, number>();
  private readonly introductions: WordIntroductionRound;
  private nextTarget = 0;

  constructor(options: TrainingOptions, count: number, requestedWords?: string[], focus: WordPractice['focus'] = 'general') {
    // A word may be referenced more than once, but has one introduction and one retirement.
    const words = requestedWords && [...new Set(requestedWords)];
    this.focus = focus;
    const collection = focus === 'collection';
    this.options = options;
    this.cards = new CardsToShow(options.library, options.learner);
    const ordered = focus === 'course' || focus === 'lesson';
    this.pool = ordered && words ? words.slice(0, count).flatMap(text => {
      const word = options.library.findWord(text);
      return word ? asPracticeWord(options.library, options.learner, word, focus === 'lesson') ?? [] : [];
    }) : collection && words ? collectionWords(options, words, count) : choosePracticeWords(options, count, words);
    this.introductions = new WordIntroductionRound(options, this.pool);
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
    return this.introductions.pending;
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

    const introduction = this.introductions.next(this.cards);
    if (introduction) {
      const text = introduction.kind === 'word-introduction' ? introduction.word.text
        : introduction.kind === 'question' ? introduction.question.wordText : undefined;
      this.activeScript = this.pool.find(target => target.word.text === text)?.script ?? this.activeScript;
      return introduction;
    }
    const previous = this.results.at(-1)?.wordText;
    const retry = this.retries.find(candidate => candidate.after <= this.results.length
      && (this.pool.length === 1 || candidate.target.word.text !== previous));
    if (retry) {
      this.retries.splice(this.retries.indexOf(retry), 1);
      return this.ask(retry.target, retry.skill);
    }

    let target = this.pool[this.nextTarget++ % this.pool.length];
    if (this.pool.length > 1 && target.word.text === previous) target = this.pool[this.nextTarget++ % this.pool.length];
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
      const memory = options.learner.getWordProgress(target.word.text)?.[skill];
      const untested = !memory && (this.focus === 'collection' || this.focus === 'course' || this.focus === 'lesson');
      const need = untested ? 1 : reviewPriority(target, skill, options, this.now);
      // Reading kana aloud alone says little about whether the learner understands the word.
      const primary = target.script === 'kanji' ? 'reading' : 'meaning';
      if (this.focus === 'course' && !memory && skill === primary && !retry) return 1.25 - 2 * asked;
      return (skill === retry ? 100 : 0) + need - 2 * asked;
    };
    const skills = WORD_SKILLS.filter(skill => {
      // A deliberate single-kanji word drill tests a dictionary reading, not
      // a second elementary character-meaning prompt. Old reviews still count.
      if (isStandaloneKanji(target) && skill !== 'reading' && skill !== 'listening'
        && skill !== retry && !reviewPriority(target, skill, options, this.now)) return false;
      if (skill === 'listening') return options.hasAudio;
      if (this.focus === 'listening') return false;
      if (skill === 'recall') return Boolean(options.learner.getWordProgress(target.word.text)?.meaning?.wasLastAnswerCorrect);
      if (skill === 'writing') return canWriteWord(options, target);
      return true;
    }).sort((first, second) => priority(second) - priority(first));

    for (const skill of skills) {
      const uses = (mode: WordMode) => (this.timesAsked.get(mode) ?? 0)
        + (mode === 'pair' && this.results.length === 0 && this.introducedWords.length > 1 ? 1 : 0);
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

  recordAnswer(step: QuestionStep, evaluation: Evaluation, rating: Rating, milliseconds: number, hasGivenUp = false): void {
    if (step.introductionCheck) return this.introductions.record(step, evaluation, hasGivenUp);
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
      courseAttempt: this.focus === 'course' && this.script === learner.settings.study.script
        && !isRetry && !evaluation.hasSeenReading && !evaluation.usedDrawingHint ? {
        script: this.script, profileId: this.options.profile.id,
        independent: exercise.answerMode === 'recall', consolidating: false,
      } : undefined,
      usedHint: evaluation.hasSeenReading, exerciseId: exercise.id, reviews: [], wordReviews, isCorrect, milliseconds, answeredAt: this.now,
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

  dismissGradedQuestion(): void {
    this.count--;
  }

  markWordAsKnown(word: Word): void {
    this.options.learner.markWordAsKnown(word.text, this.now);
    this.introductions.skip();
    this.retries = this.retries.filter(retry => retry.target.word.text !== word.text);
    const index = this.pool.findIndex(target => target.word.text === word.text);
    if (index < 0) return;
    const next = this.nextTarget % this.pool.length;
    this.pool.splice(index, 1);
    this.nextTarget = index < next ? next - 1 : next;
    // The other words keep their retrievals, not the skipped word's share.
    if (this.focus === 'course') this.count = Math.min(this.count, this.pool.length);
    if (this.focus === 'lesson' || this.focus === 'collection') {
      this.count = Math.min(this.count, this.pool.length === 1 ? 1 : this.pool.length * 3);
    }
  }

  markAsKnown(): never {
    throw new Error('Words never introduces a character.');
  }
}
