/** A running session: shows new characters and words, asks block after block, and asks missed questions again. */
import type { Character, Word } from '../content/types.ts';
import type { Rating } from '../core/memory.ts';
import { sum } from '../core/numbers.ts';
import type { Skill } from '../core/skills.ts';
import type { Exercise } from '../exercises/types.ts';
import type { Evaluation, Question } from '../questions/types.ts';
import { createAnswerRecord } from './answerReviews.ts';
import { CardsToShow, type CardStep } from './CardsToShow.ts';
import { ExerciseSelection } from './ExerciseSelection.ts';
import { createIntroductionCheck } from './introductionQuestions.ts';
import { asPracticeWord } from './practiceWords.ts';
import { WordIntroductionRound } from './WordIntroductionRound.ts';
import { IntroductionRound, type IntroductionStage } from './IntroductionRound.ts';
import { chooseNewMaterial, type NewMaterial } from './NewMaterial.ts';
import { remainingIntroductions } from './progress.ts';
import { QuestionPicker, type ChosenQuestion, type RetryRequest } from './QuestionPicker.ts';
import { MOST_TIMES_IN_CHOSEN_EXERCISE, planSession, type SessionBlock } from './SessionPlan.ts';
import { SessionScope } from './SessionScope.ts';
import { StudyAgenda } from './StudyAgenda.ts';
import type { TrainingOptions } from './trainingOptions.ts';

export interface QuestionStep {
  kind: 'question';
  exercise: Exercise;
  question: Question;
  isRetry: boolean;
  /** Part of showing new material, not a scheduled review. */
  introductionCheck?: IntroductionStage;
  /** An assessment never offers hints, strokes or an override before recording the result. */
  isExam?: boolean;
}

export type SessionStep = CardStep | QuestionStep | { kind: 'end' };

export interface SessionResult {
  symbol: string;
  wordText?: string;
  /** A matching board can miss several words in one answer. */
  missedWordTexts?: string[];
  skill: Skill;
  exercise: Exercise;
  isCorrect: boolean;
  isRetry: boolean;
}

export interface SessionProgress {
  answeredCount: number;
  totalCount: number;
}

interface PendingRetry extends RetryRequest {
  afterAnswerCount: number;
}

export class Session {
  readonly results: SessionResult[] = [];
  private readonly options: TrainingOptions;
  private readonly scope: SessionScope;
  private readonly selection: ExerciseSelection;
  private readonly agenda: StudyAgenda;
  private readonly picker: QuestionPicker;
  private readonly waitingOnly: boolean;
  private readonly blocks: SessionBlock[];
  private readonly plannedCount: number;
  /** The dashboard can inspect this plan without confirming cards or recording a review. */
  readonly newMaterial: NewMaterial;
  private readonly retryLimit: number;
  private readonly cards: CardsToShow;
  private readonly introductions: IntroductionRound;
  private readonly wordIntroductions = new Map<SessionBlock, WordIntroductionRound>();
  private wordRound?: WordIntroductionRound;
  /** A guide can be omitted later in this session. This is not a saved review or proof of recall. */
  private readonly writtenIndependently = new Set<string>();
  /** Chosen already, but waiting until the cards it needs have been shown. */
  private waitingQuestion: QuestionStep | null = null;
  private blockIndex = -1;
  private remainingInBlock = 0;
  private skippedCount = 0;
  /** Questions beyond the plan: retries, and others asked to keep a retry apart from its miss. */
  private additionalCount = 0;
  private askedRetryCount = 0;
  private pendingRetries: PendingRetry[] = [];

  constructor(options: TrainingOptions, questionCount: number = options.profile.questionCount) {
    const { library, learner, profile, random } = options;
    this.options = options;
    this.cards = new CardsToShow(library, learner);
    this.scope = new SessionScope(options);
    this.selection = new ExerciseSelection(options, this.scope.script);
    this.agenda = new StudyAgenda({
      library,
      learner,
      pool: this.scope.pool,
      canUse: exerciseId => this.selection.canPlan(exerciseId),
      isPractised: (character, skill, wordText) => (!this.scope.isConsolidating || !wordText)
        && this.scope.getPracticedSkills(character).includes(skill)
        && (wordText !== undefined ? this.scope.canReviewWord(wordText) : this.scope.canReviewCharacter(character, skill)),
      includesEverydayWords: this.scope.includesEverydayWords,
      prefersShortWriting: profile.adaptsToWeakSkills && !options.includesExtraExercises && !this.selection.exactCounts.length,
      getNow: () => this.now,
    });
    this.picker = new QuestionPicker(options, this.scope, this.agenda, questionCount);

    const { scope, selection, agenda, picker } = this;
    const newMaterial = chooseNewMaterial({ library, learner, characterTurn: options.characterTurn, scope, selection, agenda, questionCount, now: this.now });
    this.newMaterial = newMaterial;
    this.waitingOnly = Boolean(options.automatic && !options.practiceTargets && profile.source === 'new-and-known'
      && !selection.exactCounts.length && !newMaterial.characters.length && !newMaterial.words.length && !newMaterial.everydayWords.length);
    const { favorsLiked } = learner.settings.exercises;
    this.blocks = planSession({ profile, scope, selection, agenda, picker, newMaterial, random, favorsLiked, questionCount,
      waitingOnly: this.waitingOnly });
    this.introductions = new IntroductionRound(options, this.cards, this.blocks.length ? newMaterial.characters : []);
    for (const block of this.blocks) {
      const vocabulary = [...block.newWords, ...block.newEverydayWords];
      if (!vocabulary.length) continue;
      const targets = vocabulary.flatMap(word => asPracticeWord(library, learner, word, true) ?? []);
      this.wordIntroductions.set(block, new WordIntroductionRound(options, targets));
    }
    this.plannedCount = sum(this.blocks.map(block => block.questionCount));
    // Dropping redundant practice on a marked row must not also drop its error correction.
    this.retryLimit = Math.ceil(questionCount / 2);
  }

  private get now(): number {
    return (this.options.getNow ?? Date.now)();
  }

  get progress(): SessionProgress {
    return {
      answeredCount: this.results.length,
      totalCount: this.plannedCount - this.skippedCount + this.additionalCount + this.pendingRetries.length,
    };
  }

  /** Cards and checks are visible work, but not part of the graded question budget. */
  get pendingIntroductions(): number {
    const futureBlocks = this.blocks.slice(this.blockIndex + 1);
    const wordCards = sum(futureBlocks.map(block => this.wordIntroductions.get(block)?.pending ?? 0));
    const unconfirmed = this.cards.unconfirmed.filter(card => !this.wordRound || card.kind !== 'word-introduction');
    return unconfirmed.length + this.introductions.pendingChecks + wordCards + (this.wordRound?.pending ?? 0);
  }

  /** The kinds of exercise in this session, easiest first. */
  get exercises(): Exercise[] {
    return this.blocks.map(({ exercise }) => exercise);
  }

  get isConsolidating() { return this.scope.isConsolidating; }

  /** Reuse the eligible pool rather than selecting a second, potentially different route. */
  get practicePool(): ReadonlySet<Character> { return this.scope.pool; }

  /** The actual practice targets for a session without new material, in block order. */
  get reviewSymbols(): string[] {
    const entries = this.agenda.entries.filter(entry => !this.waitingOnly || entry.isWaiting);
    const symbols = [...new Set(this.exercises.flatMap(exercise => entries
      .filter(entry => entry.choices.some(choice => choice.exerciseId === exercise.id))
      .map(entry => entry.character.symbol)))];
    const focus = this.options.practiceTargets;
    return focus ? [...focus].filter(symbol => symbols.includes(symbol)) : symbols;
  }

  get introducedCharacters(): Character[] {
    return this.cards.introducedCharacters;
  }

  get introducedWords(): Word[] {
    return this.cards.introducedWords;
  }

  /** A lesson's script can differ from the one selected for daily study. */
  get script() {
    return this.scope.script;
  }

  /** A lesson with no familiar kana cannot offer review in place of today's new cards. */
  get isKanaLessonBlockedByLimit(): boolean {
    return this.scope.script !== 'kanji' && this.scope.isAboutChosenSymbols && this.scope.pool.size === 0
      && Boolean(this.options.onlySymbols?.length) && remainingIntroductions(this.options.learner, this.now) === 0;
  }

  // Steps

  /** Asking for the next step also says that the learner went on from the card before it. */
  getNextStep(): SessionStep {
    const introduction = this.introductions.next(this.confirmCardOnScreen());

    if (introduction) {
      return introduction;
    }

    const vocabulary = this.wordRound?.next(this.cards);
    if (vocabulary) return vocabulary;
    this.wordRound = undefined;
    const step = this.cards.showNext() ?? this.takeWaitingQuestion() ?? this.chooseNextStep();

    return step.kind === 'question' && !step.introductionCheck ? this.showUnlearnedCardsFirst(step) : step;
  }

  private chooseNextStep(): SessionStep {
    return this.askDueRetry() ?? this.askPlannedQuestion() ?? this.finishRetries() ?? { kind: 'end' };
  }

  private confirmCardOnScreen(): CardStep | null {
    const card = this.cards.confirmCardOnScreen(this.now);

    if (card?.kind === 'introduction') {
      const { character } = card;
      this.scope.pool.add(character);
      this.noteShown(character.symbol, [character.symbol]);
    } else if (card?.kind === 'word-introduction') {
      this.noteShown(card.word.text, [], card.word.text);
    }

    return card;
  }

  private takeWaitingQuestion(): QuestionStep | null {
    const question = this.waitingQuestion;
    this.waitingQuestion = null;

    return question;
  }

  private showUnlearnedCardsFirst(step: QuestionStep): SessionStep {
    this.cards.addUnlearnedCardsFor(step.question);
    const card = this.cards.showNext();

    if (!card) {
      return step;
    }

    this.waitingQuestion = step;

    return card;
  }

  private noteShown(shown: string, changedSymbols: string[], changedWordText?: string): void {
    this.picker.noteShown(shown);
    this.agenda.refresh(changedSymbols, changedWordText);
  }

  private askPlannedQuestion(): SessionStep | null {
    while (this.remainingInBlock > 0 || this.blockIndex < this.blocks.length - 1) {
      if (this.remainingInBlock === 0) {
        this.startNextBlock();
        const card = this.wordRound?.next(this.cards) ?? this.cards.showNext();

        if (card) {
          return card;
        }
        if (!this.remainingInBlock) continue;
      }

      const chosen = this.pickForBlock(this.blocks[this.blockIndex].exercise);

      if (chosen) {
        this.remainingInBlock -= 1;

        return this.createQuestionStep(chosen, false);
      }

      this.passRemainingOn();
    }

    return null;
  }

  private startNextBlock(): void {
    this.blockIndex += 1;
    const block = this.blocks[this.blockIndex];
    this.remainingInBlock += block.questionCount;
    this.wordRound = this.wordIntroductions.get(block);
    if (!this.wordRound && this.selection.canPlan(block.exercise.id) && !this.selection.exactCounts.length) {
      // Earlier blocks can also test this skill or consume a slot via a retry.
      // Retire unavailable slots before showing the block, not on the summary.
      const available = this.picker.remainingStageTargets(block.exercise, this.waitingOnly, this.remainingInBlock);
      this.skippedCount += this.remainingInBlock - available;
      this.remainingInBlock = available;
    }
  }

  /** Offer spare slots to the next block. Unused final slots never become filler practice. */
  private passRemainingOn(): void {
    const nextBlock = this.blocks[this.blockIndex + 1];

    if (nextBlock) {
      nextBlock.questionCount += this.remainingInBlock;
    } else {
      this.skippedCount += this.remainingInBlock;
    }

    this.remainingInBlock = 0;
  }

  private pickForBlock(exercise: Exercise): ChosenQuestion | null {
    if (this.waitingOnly) return this.picker.pickByStage(exercise, true);
    const isPlanned = this.selection.canPlan(exercise.id);
    const isChosenByLearner = this.selection.exactCounts.some(exact => exact.exercise === exercise);
    const isLastBlock = this.blockIndex === this.blocks.length - 1;
    const mostTimes = isChosenByLearner ? MOST_TIMES_IN_CHOSEN_EXERCISE : 1;
    const mayIgnoreStage = !isPlanned || isChosenByLearner;

    return (isPlanned ? this.picker.pickByStage(exercise) : null)
      ?? (mayIgnoreStage ? this.picker.pickAnything(exercise, mostTimes) : null)
      ?? (isLastBlock ? this.pickExtraPractice() : null);
  }

  /** Something from this session's kinds of exercise that was not asked yet. Tracing again would teach nothing new. */
  private pickExtraPractice(avoid?: PendingRetry): ChosenQuestion | null {
    for (const exercise of this.exercises.toReversed()) {
      const chosen = exercise.id === 'trace' ? null : this.picker.pickAnything(exercise, 1, avoid);

      if (chosen) {
        return chosen;
      }
    }

    return null;
  }

  private createQuestionStep(chosen: ChosenQuestion, isRetry: boolean): QuestionStep {
    if (!isRetry && chosen.exercise.id === 'trace' && this.writtenIndependently.has(chosen.question.symbol)) {
      chosen = this.chooseWritingAfterIntroduction(chosen);
    }
    if (this.options.contrastPair) {
      const { library, contrastPair } = this.options;
      const target = library.get(chosen.question.symbol);
      const pair = contrastPair.map(symbol => library.get(symbol));
      chosen = createIntroductionCheck(this.options, target, pair, pair) ?? chosen;
    }
    this.picker.noteAsked(chosen);

    return { kind: 'question', ...chosen, isRetry };
  }

  /** Keep a requested trace or a correction. Otherwise test the same sign
   * without the model. A kana with an ambiguous sound uses its text cue instead of dictation. */
  private chooseWritingAfterIntroduction(trace: ChosenQuestion): ChosenQuestion {
    const { profile, learner, includesExtraExercises } = this.options;
    const wantsTrace = profile.exerciseFrequencies.trace === 'often' || learner.settings.exercises.liked.includes('trace');
    if (wantsTrace || includesExtraExercises || this.selection.exactCounts.length || this.agenda.isNewWritingPaused) {
      return trace;
    }

    const alternatives = ['write-kana-sound', 'write-meaning'].flatMap(id => this.selection.planned.filter(exercise => exercise.id === id));
    return this.picker.pickRetry({ symbol: trace.question.symbol, skill: 'writing', failedExercise: trace.exercise }, alternatives) ?? trace;
  }

  // Asking again

  private askDueRetry(): QuestionStep | null {
    const dueRetry = this.pendingRetries.find(retry => retry.afterAnswerCount <= this.results.length);

    return dueRetry ? this.askRetry(dueRetry) : null;
  }

  private askRetry(retry: PendingRetry): QuestionStep | null {
    this.pendingRetries = this.pendingRetries.filter(other => other !== retry);
    const chosen = this.picker.pickRetry(retry, this.exercises);

    if (!chosen) {
      return null;
    }

    this.askedRetryCount += 1;
    this.additionalCount += 1;

    return this.createQuestionStep(chosen, true);
  }

  /** The plan is done but misses are still waiting. Other questions keep them apart; if there are none, they come now. */
  private finishRetries(): QuestionStep | null {
    if (this.pendingRetries.length === 0) {
      return null;
    }

    // The intervening question must not show the very answer we are waiting to test.
    const practice = this.pickExtraPractice(this.pendingRetries[0]);

    if (practice) {
      this.additionalCount += 1;

      return this.createQuestionStep(practice, false);
    }

    // Repeating the answer that was on the screen a moment ago would test nothing.
    const { lastAsked } = this.picker;
    const retry = this.pendingRetries.find(({ symbol, wordText }) => {
      return symbol !== lastAsked?.symbol || (wordText !== undefined && wordText !== lastAsked.wordText);
    });

    if (!retry) {
      this.pendingRetries = [];

      return null;
    }

    return this.askRetry(retry) ?? this.finishRetries();
  }

  private planRetry({ exercise, question }: QuestionStep, missed: { symbol: string; skill: Skill }): void {
    const { questionsBeforeRetry } = this.options.learner.settings.study;
    const retryCount = this.askedRetryCount + this.pendingRetries.length;
    if (questionsBeforeRetry === 0 || retryCount >= this.retryLimit) {
      return;
    }

    const { symbol, skill } = missed;
    const wordText = exercise.testsWordReading || exercise.testsWordMeaning || exercise.isAboutEverydayWords ? question.wordText : undefined;
    const isAlreadyPlanned = this.pendingRetries.some(retry => {
      return retry.symbol === symbol && retry.skill === skill && retry.wordText === wordText;
    });

    if (!isAlreadyPlanned) {
      const afterAnswerCount = this.results.length + questionsBeforeRetry;
      this.pendingRetries.push({ symbol, skill, wordText, failedExercise: exercise, afterAnswerCount });
    }
  }

  // Answers

  recordAnswer(step: QuestionStep, evaluation: Evaluation, rating: Rating, milliseconds: number, hasGivenUp = false): void {
    if (step.introductionCheck) {
      if (this.wordRound) return this.wordRound.record(step, evaluation, hasGivenUp);
      if (step.introductionCheck === 'independent' && !hasGivenUp && rating !== 'again') {
        this.writtenIndependently.add(step.question.symbol);
      }
      this.introductions.recordAnswer(step, evaluation, hasGivenUp);

      return;
    }

    const { exercise, question } = step;
    const { learner, library } = this.options;
    const record = createAnswerRecord(learner, library, { exercise, question, evaluation, rating, milliseconds, answeredAt: this.now });
    if (this.options.courseRhythm && !step.isRetry && !record.usedHint && !evaluation.usedDrawingHint && exercise.id !== 'trace') {
      record.courseAttempt = {
        profileId: this.options.profile.id, script: this.script, independent: exercise.answerMode === 'recall',
        consolidating: !this.newMaterial.characters.length && !question.wordText,
      };
    }

    learner.recordAnswer(record, symbol => this.scope.countSkillsForLearning(library.get(symbol)));
    this.agenda.refresh(new Set([question.symbol, ...record.reviews.map(({ symbol }) => symbol)]), question.wordText);

    const { symbol, skill } = question;
    this.results.push({ symbol, skill, wordText: question.wordText, exercise, isCorrect: record.isCorrect, isRetry: step.isRetry });

    if (!record.isCorrect) {
      const missedReview = record.reviews.find(review => review.rating === 'again' && learner.isIntroduced(review.symbol));
      this.planRetry(step, missedReview ?? question);
    }
  }

  /** This slot was seen, but it ends without an answer or an FSRS review. */
  dismissGradedQuestion(): void {
    this.skippedCount++;
  }

  /** A reminder may already have a question waiting behind it, including a
   * matching board whose first symbol differs from the reminder's symbol. */
  private discardExcludedQuestion(): void {
    const waiting = this.waitingQuestion;
    if (waiting && this.scope.excludes(waiting.question, waiting.exercise.id)) {
      this.waitingQuestion = null;
      this.dismissGradedQuestion();
    }
  }

  /** The learner already knew the character that was just shown. */
  markAsKnown(character: Character): void {
    const { learner, library } = this.options;
    const skills = library.getSkills(character);
    const previous = learner.getProgress(character.symbol);
    if (previous && Object.keys(previous.memories).length) {
      // An explicit skip during a review must never erase an earlier answer.
      learner.markMissingSkillsAsKnown(character.symbol, skills, this.now);
    } else {
      learner.markAsKnown(character.symbol, skills, this.now);
    }
    this.introductions.skip();
    this.scope.skipCharacter(character.symbol);
    this.discardExcludedQuestion();
    this.pendingRetries = this.pendingRetries.filter(retry => retry.symbol !== character.symbol || retry.wordText !== undefined);
    if (this.newMaterial.characters.includes(character)) {
      for (const block of this.blocks.slice(this.blockIndex + 1)) {
        if (block.exercise.needsWords || block.exercise.isAboutEverydayWords) continue;
        const explicit = this.selection.exactCounts.some(choice => choice.exercise === block.exercise);
        block.capacity = Math.max(0, block.capacity - (explicit ? MOST_TIMES_IN_CHOSEN_EXERCISE : 1));
        const removed = Math.max(0, block.questionCount - block.capacity);
        block.questionCount -= removed;
        this.skippedCount += removed;
      }
    }
    this.agenda.refresh([character.symbol]);
  }

  markWordAsKnown(word: Word): void {
    this.wordRound?.skip();
    this.scope.skipWord(word.text);
    this.discardExcludedQuestion();
    this.pendingRetries = this.pendingRetries.filter(retry => retry.wordText !== word.text);
    this.options.learner.markWordAsKnown(word.text, this.now);
    this.agenda.refresh([], word.text);
  }
}
