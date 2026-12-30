/** Picks the next question of one kind: what is most urgent, without asking about the same character again and again. */
import type { Character } from '../content/types.ts';
import { clamp } from '../core/numbers.ts';
import type { Difficulty } from '../core/profiles.ts';
import { getStrength, isDue } from '../core/memory.ts';
import type { Skill } from '../core/skills.ts';
import type { Exercise, ExerciseContext } from '../exercises/types.ts';
import type { Question } from '../questions/types.ts';
import { recentKanaContrast } from './kanaContrast.ts';
import { isOnlyTraced, MOST_MARKED_SHARE, MOST_TRACES } from './learningPlan.ts';
import type { NewMaterial } from './NewMaterial.ts';
import type { SessionScope } from './SessionScope.ts';
import { getReviewNeed, type StudyAgenda, type StudyChoice, type StudyEntry } from './StudyAgenda.ts';
import type { TrainingOptions } from './trainingOptions.ts';
import { listSymbolsInWord } from './wordSymbols.ts';

export interface ChosenQuestion {
  exercise: Exercise;
  question: Question;
}

export interface RetryRequest {
  symbol: string;
  skill: Skill;
  /** Set when this word was missed, not only its character. */
  wordText?: string;
  failedExercise: Exercise;
}

interface AskedQuestion {
  symbol: string;
  /** Every character involved, those of the word included. */
  symbols: string[];
  exerciseId: string;
  skill: Skill;
  wordText?: string;
}

interface Candidate {
  character: Character;
  symbols: string[];
  skill: Skill;
  wordText?: string;
  suitability: number;
}

const DIFFICULTY_OFFSET: Record<Difficulty, number> = { adaptive: 0, easy: -0.3, normal: 0.05, hard: 0.4 };
const NEED_WITHOUT_MEMORY = 1.5;
const NEW_MATERIAL_BONUS = 4;
const LOOK_ALIKE_BONUS = 1.5;
/** Looking closely at every character would be slow once thousands are known. */
const CLOSELY_CONSIDERED_CHARACTERS = 40;
const CONSIDERED_CANDIDATES = 6;
const MOST_GENERATION_ATTEMPTS = 80;

export class QuestionPicker {
  private readonly options: TrainingOptions;
  private readonly scope: SessionScope;
  private readonly agenda: StudyAgenda;
  private readonly questionCount: number;
  private readonly asked: AskedQuestion[] = [];
  /** Characters and words first shown in this session. They are asked before anything else. */
  private readonly newlyShown = new Set<string>();

  constructor(options: TrainingOptions, scope: SessionScope, agenda: StudyAgenda, questionCount: number) {
    this.options = options;
    this.scope = scope;
    this.agenda = agenda;
    this.questionCount = questionCount;
  }

  get lastAsked(): AskedQuestion | undefined {
    return this.asked.at(-1);
  }

  noteShown(symbolOrWord: string): void {
    this.newlyShown.add(symbolOrWord);
  }

  // Picking

  /** A retry can already have used a later block's question. Multiple kanji in
   * the same listening word still make just one distinct prompt. */
  remainingStageTargets(exercise: Exercise, waitingOnly: boolean, limit: number): number {
    const targets = new Set<string>();
    for (const entry of this.agenda.entries) {
      if (waitingOnly && !entry.isWaiting) continue;
      const choice = entry.choices.find(choice => choice.exerciseId === exercise.id);
      if (!choice || this.countAskedByStage(exercise, entry.character.symbol, choice)) continue;
      targets.add(choice.wordText ?? entry.id);
      if (targets.size >= limit) break;
    }
    return targets.size;
  }

  /** A question from the learning plan, about something that is at the stage of this exercise. */
  pickByStage(exercise: Exercise, waitingOnly = false): ChosenQuestion | null {
    const mostTimes = exercise.id === 'trace' ? MOST_TRACES : 1;
    const candidates = this.agenda.entries.flatMap((entry): Candidate[] => {
      if (waitingOnly && !entry.isWaiting) return [];
      const choice = entry.choices.find(({ exerciseId }) => exerciseId === exercise.id);

      if (!choice || this.countAskedByStage(exercise, entry.character.symbol, choice) >= mostTimes) {
        return [];
      }

      const { character, symbols } = entry;

      return [{ character, symbols, skill: choice.skill, wordText: choice.wordText, suitability: this.getSuitability(entry.need, symbols, choice.wordText) }];
    });

    return this.pickFrom(exercise, candidates);
  }

  /** A question about anything the learner was shown, whatever its stage. For extra exercises and extra practice. */
  pickAnything(exercise: Exercise, mostTimes: number, avoid?: RetryRequest): ChosenQuestion | null {
    // A word may be generated from different anchor characters. Check its actual identity.
    const eligible = (question: Question) => {
      if (question.wordText && this.countAsked(exercise, question.symbol, question.wordText) >= mostTimes) return false;
      if (!avoid) return true;
      return avoid.wordText ? question.wordText !== avoid.wordText
        : question.symbol !== avoid.symbol && !question.wordText?.includes(avoid.symbol);
    };
    if (exercise.isAboutEverydayWords) {
      return this.pickFrom(exercise, this.listEverydayWords(), eligible);
    }

    const candidates = this.listNeedyCharacters(exercise).flatMap(({ character, skill, need }): Candidate[] => {
      const { symbol } = character;

      if (this.countAsked(exercise, symbol) >= mostTimes) {
        return [];
      }

      return [{ character, symbols: [symbol], skill, suitability: this.getSuitability(need, [symbol]) }];
    });

    return this.pickFrom(exercise, candidates, eligible);
  }

  /** Asks again about something that was missed, with one of the given exercises. */
  pickRetry({ symbol, skill, wordText, failedExercise }: RetryRequest, exercises: Exercise[]): ChosenQuestion | null {
    const character = this.options.library.get(symbol);
    const teachesTheSame = (exercise: Exercise) => {
      if (failedExercise.isAboutEverydayWords || exercise.isAboutEverydayWords) {
        return failedExercise.isAboutEverydayWords === exercise.isAboutEverydayWords;
      }

      if (wordText === undefined) {
        return exercise.targetSkills.includes(skill);
      }

      return failedExercise.testsWordMeaning ? exercise.testsWordMeaning === true : exercise.testsWordReading === true;
    };
    const otherExercises = exercises.filter(exercise => exercise !== failedExercise && teachesTheSame(exercise));

    for (const exercise of [...otherExercises, failedExercise]) {
      const askedSkill = exercise.targetSkills.includes(skill) ? skill : exercise.targetSkills[0];
      const question = this.generate(exercise, { character, symbols: [symbol], skill: askedSkill, wordText, suitability: 1 }, this.createContext());

      if (question) {
        return { exercise, question };
      }
    }

    return null;
  }

  canAsk(exercise: Exercise): boolean {
    if (exercise.isAboutEverydayWords) {
      return this.listEverydayWords().length > 0;
    }

    const context = this.createContext();

    return this.listNeedyCharacters(exercise).some(({ character, skill }) => {
      return this.generate(exercise, { character, symbols: [character.symbol], skill, suitability: 1 }, context) !== null;
    });
  }

  /** A direct exercise can require a stroke count, a suitable compound or
   * enough different pairs. Probe the same generator with the planned cards
   * visible, without spending the learner's random draws or saving any card. */
  countEligibleTargets(exercise: Exercise, material: NewMaterial, limit: number): number {
    const context = this.createContext();
    context.random = context.random.fork();
    for (const character of material.characters) context.knownSymbols.add(character.symbol);
    for (const word of material.words) context.shownWordTexts.add(word.text);
    const candidates = this.listNeedyCharacters(exercise, material.characters);
    const targets = new Set<string>();
    for (const { character, skill } of candidates) {
      const target = { character, symbols: [character.symbol], skill, suitability: 1 };
      const question = this.generate(exercise, target, context);
      if (!question) continue;
      // A compound can be generated from several of its component kanji.
      targets.add(question.wordText ?? character.symbol);
      if (targets.size >= limit) break;
    }
    return targets.size;
  }

  /** How urgent the questions are that this exercise could ask, whatever their stage. */
  listNeeds(exercise: Exercise): number[] {
    return this.listNeedyCharacters(exercise).map(({ need }) => need).filter(need => need >= 1);
  }

  noteAsked({ exercise, question }: ChosenQuestion): void {
    const { symbol, skill, wordText } = question;
    const word = wordText === undefined ? undefined : this.options.library.findWord(wordText);
    const symbolsInWord = word ? listSymbolsInWord(this.options.library, word) : [];
    const symbols = question.isAboutEverydayWord ? [wordText!] : [...new Set([symbol, ...symbolsInWord])];

    this.asked.push({ symbol, symbols, skill, wordText, exerciseId: exercise.id });
  }

  // Candidates

  /** Every common kana word the learner was shown, whatever its stage. */
  private listEverydayWords(): Candidate[] {
    return this.agenda.entries.flatMap(({ everydayWordText, character, symbols, need }) => {
      const suitability = this.getSuitability(need, symbols, everydayWordText);

      return everydayWordText === undefined ? [] : [{ character, symbols, skill: 'vocabulary', wordText: everydayWordText, suitability }];
    });
  }

  /** The skill of each known character that this exercise trains and that needs it most. */
  private listNeedyCharacters(exercise: Exercise, upcoming: Character[] = []): { character: Character; skill: Skill; need: number }[] {
    const isWritingPaused = this.agenda.isNewWritingPaused && exercise.answerMode === 'recall';
    const characters = [...this.scope.pool, ...upcoming].flatMap(character => {
      const isPaused = (skill: Skill) => isWritingPaused && skill === 'writing' && isOnlyTraced(this.options.learner.getMemory(character.symbol, skill));
      const skills = this.scope.getPracticedSkills(character).filter(skill => {
        return exercise.targetSkills.includes(skill) && !isPaused(skill)
          && (exercise.needsWords || this.scope.canReviewCharacter(character, skill));
      });
      const needs = skills.map(skill => ({ character, skill, need: this.getNeed(character, skill) }));
      const [greatest] = needs.toSorted((first, second) => second.need - first.need);

      return greatest ? [greatest] : [];
    });
    const spacedNeed = ({ character, need }: { character: Character; need: number }) => this.getSuitability(need, [character.symbol]);

    return characters.toSorted((first, second) => spacedNeed(second) - spacedNeed(first)).slice(0, CLOSELY_CONSIDERED_CHARACTERS);
  }

  private getNeed({ symbol }: Character, skill: Skill): number {
    const { learner, getNow = Date.now } = this.options;
    const memory = learner.getMemory(symbol, skill);
    const policy = learner.getReviewPolicy([symbol]);
    const now = getNow();

    return memory ? getReviewNeed(memory, policy, now, isDue(memory, policy, now)) : NEED_WITHOUT_MEMORY;
  }

  /** The two readings of a kanji count as two topics, so one session may ask for both. */
  private countAskedByStage(exercise: Exercise, symbol: string, { skill, wordText }: StudyChoice): number {
    if (wordText !== undefined) {
      return this.countAsked(exercise, symbol, wordText);
    }

    return this.asked.filter(asked => asked.symbol === symbol && asked.skill === skill && asked.exerciseId === exercise.id).length;
  }

  private countAsked(exercise: Exercise, symbol: string, wordText?: string): number {
    return this.asked.filter(asked => {
      const isSameTopic = wordText === undefined ? asked.symbol === symbol : asked.wordText === wordText;

      return isSameTopic && asked.exerciseId === exercise.id;
    }).length;
  }

  private getSuitability(need: number, symbols: string[], wordText?: string): number {
    const timesAsked = this.asked.filter(asked => symbols.some(symbol => asked.symbols.includes(symbol))).length;
    const wasJustAsked = this.asked.slice(-3).some(asked => symbols.some(symbol => asked.symbols.includes(symbol)));
    const isNew = wordText === undefined ? symbols.some(symbol => this.newlyShown.has(symbol)) : this.newlyShown.has(wordText);
    const isLikeLast = this.isLookAlikeOfLast(symbols);

    return (need + 0.01) * 0.55 ** timesAsked * (wasJustAsked ? 0.03 : 1) * (isNew ? NEW_MATERIAL_BONUS : 1) * (isLikeLast ? LOOK_ALIKE_BONUS : 1);
  }

  /** Two characters that look alike are told apart best when asked one after the other. */
  private isLookAlikeOfLast(symbols: string[]): boolean {
    const lastSymbol = this.lastAsked?.symbol;

    return lastSymbol !== undefined && symbols.some(symbol => this.options.library.find(symbol)?.similar.includes(lastSymbol));
  }

  // Choosing among them

  private pickFrom(exercise: Exercise, candidates: Candidate[], eligible?: (question: Question) => boolean): ChosenQuestion | null {
    const { random } = this.options;
    const context = this.createContext();
    const remaining = this.keepApart(candidates).toSorted((first, second) => second.suitability - first.suitability);

    // Not every character suits every exercise, so this keeps trying until one yields a question.
    for (let attempt = 0; attempt < MOST_GENERATION_ATTEMPTS && remaining.length > 0; attempt++) {
      const chosen = random.pickWeighted(remaining.slice(0, CONSIDERED_CANDIDATES), candidate => candidate.suitability + 1e-6);
      remaining.splice(remaining.indexOf(chosen), 1);
      const question = this.generate(exercise, chosen, context);

      if (question && (!eligible || eligible(question))) {
        return { exercise, question };
      }
    }

    return null;
  }

  /** Leaves out what was asked a moment ago, and marked characters once they have had their share. */
  private keepApart(candidates: Candidate[]): Candidate[] {
    const involvesLast = ({ symbols }: Candidate) => symbols.some(symbol => this.lastAsked?.symbols.includes(symbol));
    const others = candidates.filter(candidate => !involvesLast(candidate));

    if (this.scope.isAboutChosenSymbols) {
      return others.length > 0 ? others : candidates;
    }

    const unmarkedRepeats = candidates.filter(candidate => involvesLast(candidate) && !this.isMarked(candidate.symbols, candidate.wordText));
    const spaced = others.length > 0 ? others : unmarkedRepeats;

    return this.haveMarkedHadTheirShare() ? spaced.filter(({ symbols, wordText }) => !this.isMarked(symbols, wordText)) : spaced;
  }

  private isMarked(symbols: string[], wordText?: string): boolean {
    const { learner } = this.options;
    return (wordText !== undefined && learner.isDifficultWord(wordText)) || symbols.some(symbol => learner.isRepeatedMoreOften(symbol));
  }

  private haveMarkedHadTheirShare(): boolean {
    const markedCount = this.asked.filter(({ symbols, wordText }) => this.isMarked(symbols, wordText)).length;

    if (markedCount < Math.floor(this.questionCount * MOST_MARKED_SHARE)) {
      return false;
    }

    const isUnmarkedAndWaiting = (entry: StudyEntry) => entry.isWaiting && !this.isMarked(entry.symbols, entry.choices[0].wordText);

    return this.agenda.entries.some(isUnmarkedAndWaiting);
  }

  // Making the question

  private createContext(): ExerciseContext {
    const { learner, library, random } = this.options;
    const { levels } = this.scope;
    const recentWordTexts = this.asked.slice(-12).flatMap(asked => asked.wordText ?? []);

    return {
      library,
      random,
      knownSymbols: new Set(learner.introducedSymbols.filter(symbol => library.has(symbol))),
      levels: levels.length > 0 ? levels : [5],
      confusions: learner.confusions,
      traps: learner.traps,
      recentWordTexts: new Set(recentWordTexts),
      shownWordTexts: this.scope.practiceWordTexts,
      preferredReadings: learner.allPreferredReadings,
    };
  }

  private generate(exercise: Exercise, { character, skill, wordText }: Candidate, context: ExerciseContext): Question | null {
    const difficulty = exercise.isAboutEverydayWords ? this.getWordDifficulty(wordText!) : this.getQuestionDifficulty(character.symbol, skill);
    const { automatic, learner, getNow = Date.now } = this.options;
    const kanaContrast = automatic && character.script !== 'kanji' && exercise.answerMode === 'choosing' && !exercise.needsWords
      ? recentKanaContrast(context.library, learner, character, getNow())?.symbol
      : undefined;

    const question = exercise.generate({ ...context, onlyWordText: wordText, kanaContrast }, character, { skill, difficulty });
    return question && !this.scope.excludes(question, exercise.id) ? question : null;
  }

  private getWordDifficulty(wordText: string): number {
    const { learner, profile, getNow = Date.now } = this.options;
    const meaning = learner.getWordProgress(wordText)?.meaning ?? undefined;

    return toDifficulty(getStrength(meaning, 'vocabulary', getNow()), profile.difficulty);
  }

  private getQuestionDifficulty(symbol: string, skill: Skill): number {
    const { learner, profile, getNow = Date.now } = this.options;

    return toDifficulty(learner.getStrength(symbol, skill, getNow()), profile.difficulty);
  }
}

function toDifficulty(strength: number, wanted: Difficulty): number {
  return clamp(0.15 + 0.75 * strength + DIFFICULTY_OFFSET[wanted], 0, 1);
}
