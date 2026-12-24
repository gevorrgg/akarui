/**
 * Decides what to ask next. It knows exercises only through their descriptions.
 *
 *   getNeed       how much a memory wants practice: forgetting, misses, imbalance, difficulty
 *   createPlan    turns the session's percentages and exact counts into an ordered list of slots
 *   chooseQuestion  the best character, skill and exercise for a slot, with some variety
 */
import { ALL_LEVELS, type ContentLibrary } from '../content/ContentLibrary.ts';
import type { Character, KanaGroup, KanjiLevel, Script } from '../content/types.ts';
import { ALL_CATEGORIES, type Category } from '../core/categories.ts';
import type { Learner } from '../core/Learner.ts';
import { getRecallChance, isDue } from '../core/memory.ts';
import { average, clamp, divideProportionally, sum } from '../core/numbers.ts';
import type { Difficulty, ExerciseFrequency, TrainingProfile } from '../core/profiles.ts';
import type { RandomSource } from '../core/random.ts';
import { ALL_SKILLS, type Skill } from '../core/skills.ts';
import { ALL_EXERCISES } from '../exercises/index.ts';
import type { Exercise, ExerciseContext } from '../exercises/types.ts';
import type { Question } from '../questions/types.ts';

export interface TrainingOptions {
  library: ContentLibrary;
  learner: Learner;
  profile: TrainingProfile;
  random: RandomSource;
  hasAudio: boolean;
  /** Practise only these characters. */
  onlySymbols?: string[];
  /** Practise the kanji of this level only, whatever the learner studies otherwise. */
  onlyLevel?: KanjiLevel;
  getNow?: () => number;
}

export interface Slot {
  category: Category;
  exerciseId?: string;
}

export interface RetryRequest {
  symbol: string;
  skill: Skill;
  /** The exercise that was just failed. A different one is used to ask again. */
  failedExerciseId: string;
}

export interface ChosenQuestion {
  exercise: Exercise;
  question: Question;
}

interface AskedQuestion {
  symbol: string;
  skill: Skill;
  exerciseId: string;
  wordText?: string;
}

interface Candidate {
  exercise: Exercise;
  character: Character;
  skill: Skill;
  suitability: number;
}

/** A skill is worth practising only once an easier one has been touched. */
const EARLIER_SKILL: Partial<Record<Skill, Skill>> = {
  meaning: 'recognition',
  onyomi: 'recognition',
  kunyomi: 'recognition',
  writing: 'recognition',
  listening: 'recognition',
  vocabulary: 'recognition',
};

const DIFFICULTY_OFFSET: Record<Difficulty, number> = { adaptive: 0, easy: -0.3, normal: 0.05, hard: 0.4 };
const FREQUENCY_WEIGHT: Record<ExerciseFrequency, number> = { rarely: 0.35, normal: 1, often: 2.5 };
/** Likes and dislikes nudge the choice; the session type's own frequencies still apply on top. */
const LIKED_WEIGHT = 1.8;
const DISLIKED_WEIGHT = 0.3;

/** Looking closely at every character would be slow once thousands are known. */
const CLOSELY_CONSIDERED_CHARACTERS = 40;
const MOST_GENERATION_ATTEMPTS = 80;
const CONSIDERED_CANDIDATES = 6;

export class Scheduler {
  readonly library: ContentLibrary;
  readonly learner: Learner;
  readonly profile: TrainingProfile;
  readonly random: RandomSource;
  readonly getNow: () => number;
  readonly pool: Character[];
  usableExercises: Exercise[];
  private readonly hasAudio: boolean;
  private readonly onlySymbols?: string[];
  private readonly onlyLevel?: KanjiLevel;
  private readonly asked: AskedQuestion[] = [];

  constructor(options: TrainingOptions) {
    this.library = options.library;
    this.learner = options.learner;
    this.profile = options.profile;
    this.random = options.random;
    this.hasAudio = options.hasAudio;
    this.onlySymbols = options.onlySymbols;
    this.onlyLevel = options.onlyLevel;
    this.getNow = options.getNow ?? Date.now;
    this.usableExercises = ALL_EXERCISES.filter(exercise => this.isExerciseUsable(exercise));
    this.pool = this.collectKnownCharacters();
  }

  /** What is studied: the learner's script and levels, or one level of kanji for a level session. */
  private get studyScope(): { script: Script; levels: KanjiLevel[]; kanaGroups: KanaGroup[] } {
    const { script, levels, kanaGroups } = this.learner.settings.study;

    return this.onlyLevel === undefined ? { script, levels, kanaGroups } : { script: 'kanji', levels: [this.onlyLevel], kanaGroups };
  }

  private isExerciseUsable(exercise: Exercise): boolean {
    const { disabledExerciseIds, enabledSkills, recallShare } = this.profile;
    const { script } = this.studyScope;
    const isRecall = exercise.answerMode === 'recall';

    const suitsScript = exercise.scripts.includes(script);
    const isEnabled = !disabledExerciseIds.includes(exercise.id);
    const canBeHeard = this.hasAudio || !exercise.needsAudio;
    const trainsEnabledSkill = exercise.targetSkills.some(skill => enabledSkills.includes(skill));
    const suitsRecallShare = isRecall ? recallShare > 0 : recallShare < 100;
    // An exercise the session type always includes was chosen explicitly, so a dislike cannot drop it.
    const isAlwaysIncluded = (this.profile.exactQuestionCounts[exercise.id] ?? 0) > 0;
    const isExcludedByDislike = this.getPreference(exercise.id) === 'disliked'
      && this.learner.settings.exercises.dislikedHandling === 'exclude' && !isAlwaysIncluded;

    return suitsScript && isEnabled && canBeHeard && trainsEnabledSkill && suitsRecallShare && !isExcludedByDislike;
  }

  private getPreference(exerciseId: string): 'liked' | 'disliked' | 'neutral' {
    const { liked, disliked } = this.learner.settings.exercises;

    if (liked.includes(exerciseId)) {
      return 'liked';
    }

    return disliked.includes(exerciseId) ? 'disliked' : 'neutral';
  }

  private getPreferenceWeight(exerciseId: string): number {
    const preference = this.getPreference(exerciseId);

    if (preference === 'liked') {
      return this.learner.settings.exercises.favorsLiked ? LIKED_WEIGHT : 1;
    }

    return preference === 'disliked' ? DISLIKED_WEIGHT : 1;
  }

  // Which characters

  private isInScope(character: Character): boolean {
    const { source, customSymbols, maximumStrokes } = this.profile;
    const { script, levels, kanaGroups } = this.studyScope;

    if (this.onlySymbols) {
      return this.onlySymbols.includes(character.symbol);
    }

    if (character.script !== script) {
      return false;
    }

    if (script !== 'kanji') {
      return kanaGroups.includes(character.kanaGroup);
    }

    if (source === 'custom') {
      return customSymbols.includes(character.symbol);
    }

    const isWithinStrokeLimit = maximumStrokes === 0 || character.strokeCount <= maximumStrokes;

    return levels.includes(character.level) && isWithinStrokeLimit;
  }

  private collectKnownCharacters(): Character[] {
    const { source, skipsMastered } = this.profile;
    const introduced = this.learner.introducedSymbols.flatMap(symbol => this.library.find(symbol) ?? []);
    const inScope = introduced.filter(character => this.isInScope(character));

    if (this.onlySymbols) {
      return inScope;
    }

    const wantsOnlyMissed = source === 'missed';

    return inScope.filter(character => {
      const isUnwantedMastered = skipsMastered && this.isMastered(character);
      const isUnwantedReliable = wantsOnlyMissed && !this.hasBeenMissedOften(character);

      return !isUnwantedMastered && !isUnwantedReliable;
    });
  }

  private isMastered(character: Character): boolean {
    const skills = this.library.getSkills(character);

    return this.learner.summarize(character.symbol, skills, this.getNow()).isMastered;
  }

  private hasBeenMissedOften({ symbol }: Character): boolean {
    const memories = Object.values(this.learner.getProgress(symbol)?.memories ?? {});

    return memories.some(memory => {
      const missShare = memory.lapseCount / memory.reviewCount;

      return !memory.wasLastAnswerCorrect || missShare > 0.25;
    });
  }

  getPracticedSkills(character: Character): Skill[] {
    const { enabledSkills } = this.profile;

    return this.library.getSkills(character).filter(skill => {
      const canBeHeard = this.hasAudio || skill !== 'listening';

      return enabledSkills.includes(skill) && canBeHeard;
    });
  }

  private countStartedSkills({ symbol }: Character): number {
    return Object.keys(this.learner.getProgress(symbol)?.memories ?? {}).length;
  }

  private isStillShaky(character: Character): boolean {
    const skillCount = this.getPracticedSkills(character).length;

    return this.countStartedSkills(character) < Math.min(3, skillCount);
  }

  /** New characters for this session: fewer when reviews have piled up or recent ones are still shaky. */
  chooseNewCharacters(): Character[] {
    const candidates = this.listNewCandidates();

    if (this.onlySymbols) {
      return candidates;
    }

    const { source, questionCount } = this.profile;
    const isReviewOnly = source === 'known' || source === 'missed';

    if (isReviewOnly) {
      return [];
    }

    const now = this.getNow();
    const introducedToday = this.learner.getDay(now).introducedCount;
    const remainingToday = Math.max(0, this.learner.settings.study.newPerDay - introducedToday);
    const comfortableCount = Math.min(remainingToday, Math.ceil(questionCount / 3));

    const overdueCount = this.pool.filter(character => {
      const skills = this.getPracticedSkills(character);

      return skills.some(skill => this.learner.isSkillDue(character.symbol, skill, now));
    }).length;
    const shakyCount = this.pool.filter(character => this.isStillShaky(character)).length;
    const slowdown = Math.floor(overdueCount / 12) + Math.ceil(shakyCount / 2);

    const isStartingFromNothing = this.pool.length === 0;
    const fewest = isStartingFromNothing ? 1 : 0;
    const newCount = Math.max(fewest, comfortableCount - slowdown);

    return candidates.slice(0, newCount);
  }

  private listNewCandidates(): Character[] {
    const { source, customSymbols, order } = this.profile;
    const { script, levels, kanaGroups } = this.studyScope;
    const { library } = this;

    function listCharacters(onlySymbols?: string[]): Character[] {
      if (onlySymbols) {
        return onlySymbols.flatMap(symbol => library.find(symbol) ?? []);
      }

      if (script !== 'kanji') {
        const kana = library.getKana(script);

        return kana.filter(({ kanaGroup }) => kanaGroups.includes(kanaGroup));
      }

      if (source === 'custom') {
        return [...new Set(customSymbols)].flatMap(symbol => library.find(symbol) ?? []);
      }

      const easiestLevelFirst = ALL_LEVELS.filter(level => levels.includes(level));

      return easiestLevelFirst.flatMap((level: KanjiLevel) => library.getKanjiOfLevel(level));
    }

    const unseen = listCharacters(this.onlySymbols).filter(character => {
      return !this.learner.isIntroduced(character.symbol) && this.isInScope(character);
    });

    if (order === 'frequency') {
      return unseen.toSorted((first, second) => first.frequencyRank - second.frequencyRank);
    }

    if (order === 'strokes') {
      return unseen.toSorted((first, second) => first.strokeCount - second.strokeCount);
    }

    return unseen;
  }

  addToPool(character: Character): void {
    if (!this.pool.includes(character)) {
      this.pool.push(character);
    }
  }

  // How urgent

  /** 0 means leave it alone, about 3 means urgent. */
  getNeed(character: Character, skill: Skill): number {
    const { symbol } = character;
    const memory = this.learner.getMemory(symbol, skill);

    return memory ? this.getReviewNeed(character, skill) : this.getFirstPracticeNeed(character, skill);
  }

  private getBestStrength({ symbol }: Character): number {
    const now = this.getNow();

    return Math.max(...ALL_SKILLS.map(skill => this.learner.getStrength(symbol, skill, now)));
  }

  private getFirstPracticeNeed(character: Character, skill: Skill): number {
    const earlierSkill = EARLIER_SKILL[skill];
    const isReady = earlierSkill === undefined || this.learner.getMemory(character.symbol, earlierSkill) !== undefined;
    const readiness = isReady ? 0.75 : 0.25;
    const headStart = 0.5 * this.getBestStrength(character);

    // A character that was only just introduced must be followed up soon.
    let followUp = 0;

    if (this.countStartedSkills(character) === 0) {
      followUp = 2.5;
    } else if (this.isStillShaky(character)) {
      followUp = 0.8;
    }

    return readiness + headStart + followUp;
  }

  private getReviewNeed(character: Character, skill: Skill): number {
    const now = this.getNow();
    const policy = this.learner.reviewPolicy;
    const memory = this.learner.getMemory(character.symbol, skill)!;
    const isReviewDue = isDue(memory, policy, now);

    const allowedForgetting = 1 - policy.desiredRetention;
    const currentForgetting = 1 - getRecallChance(memory, now);
    const relativeForgetting = Math.min(2, currentForgetting / allowedForgetting);
    const forgetting = isReviewDue ? Math.max(1, relativeForgetting) : relativeForgetting;

    const lastMiss = !memory.wasLastAnswerCorrect && isReviewDue ? 0.9 : 0;
    const pastMisses = (0.6 * memory.lapseCount) / (memory.reviewCount + 1);
    const strength = this.learner.getStrength(character.symbol, skill, now);
    const imbalance = 0.6 * Math.max(0, this.getBestStrength(character) - strength);
    const hardness = (0.25 * (memory.difficulty - 5)) / 5;
    const missingProof = memory.unaidedSuccessCount === 0 ? 0.15 : 0;

    const need = forgetting + lastMiss + pastMisses + imbalance + hardness + missingProof;

    return Math.max(0.03, need);
  }

  // How well an exercise suits

  /** Exercises should sit just above what the learner can already do. */
  private getFit(exercise: Exercise, strength: number): number {
    const { difficulty, recallShare } = this.profile;
    const recallOffset = (recallShare - 50) / 50;
    const idealLoad = clamp(1.2 + 5 * strength + 2.5 * DIFFICULTY_OFFSET[difficulty] + recallOffset, 1, 5);
    const distance = exercise.cognitiveLoad - idealLoad;
    const loadFit = Math.exp(-(distance ** 2) / 4.5);

    const share = recallShare / 100;
    const modeShare = exercise.answerMode === 'recall' ? share : 1 - share;
    const modeFit = 0.15 + 1.7 * modeShare;

    return loadFit * modeFit;
  }

  /** Favours exercises the learner has hardly met, once they are within reach. */
  private getNovelty(exercise: Exercise, strength: number): number {
    const reachableLoad = 1.2 + 5 * strength + 1.5;
    const isOutOfReach = exercise.cognitiveLoad > reachableLoad;

    if (isOutOfReach) {
      return 1;
    }

    const { answerCount } = this.learner.getExerciseStatistics(exercise.id);

    return 1 + 0.7 / (1 + answerCount / 2);
  }

  getQuestionDifficulty(symbol: string, skill: Skill): number {
    const strength = this.learner.getStrength(symbol, skill, this.getNow());

    return clamp(0.15 + 0.75 * strength + DIFFICULTY_OFFSET[this.profile.difficulty], 0, 1);
  }

  // Planning

  private getUsableCategories(): Category[] {
    return ALL_CATEGORIES.filter(category => {
      return this.usableExercises.some(exercise => exercise.category === category);
    });
  }

  /** The learner's percentages, optionally moved toward the skills that need work. */
  getCategoryWeights(): Map<Category, number> {
    const { categoryShares, adaptsToWeakSkills } = this.profile;
    const categories = this.getUsableCategories();
    let weights = categories.map(category => Math.max(0, categoryShares[category]));

    if (adaptsToWeakSkills && this.pool.length > 0) {
      const adjustments = this.getWeaknessAdjustments(categories);
      weights = weights.map((weight, index) => weight * adjustments[index]);
    }

    if (sum(weights) === 0) {
      weights = categories.map(() => 1);
    }

    return new Map(categories.map((category, index) => [category, weights[index]]));
  }

  private getWeaknessAdjustments(categories: Category[]): number[] {
    const needBySkill = new Map(ALL_SKILLS.map(skill => [skill, this.getTypicalNeed(skill)]));

    const needByCategory = categories.map(category => {
      const exercises = this.usableExercises.filter(exercise => exercise.category === category);
      const trainedSkills = [...new Set(exercises.flatMap(exercise => exercise.targetSkills))];

      return average(trainedSkills.map(skill => needBySkill.get(skill)!));
    });
    const averageNeed = average(needByCategory) || 1;

    return needByCategory.map(need => clamp(need / averageNeed, 0.4, 2.2));
  }

  private getTypicalNeed(skill: Skill): number {
    const charactersWithSkill = this.pool.filter(character => this.library.getSkills(character).includes(skill));
    const needs = charactersWithSkill.map(character => this.getNeed(character, skill));
    const mostUrgentNeeds = needs.toSorted((first, second) => second - first).slice(0, 15);

    return average(mostUrgentNeeds);
  }

  createPlan(questionCount: number): Slot[] {
    const exactSlots = this.usableExercises.flatMap((exercise): Slot[] => {
      const count = this.profile.exactQuestionCounts[exercise.id] ?? 0;

      return Array.from({ length: count }, () => ({ category: exercise.category, exerciseId: exercise.id }));
    });

    const weights = this.getCategoryWeights();
    const categories = [...weights.keys()];
    const remainingCount = Math.max(0, questionCount - exactSlots.length);
    const countByCategory = divideProportionally(remainingCount, [...weights.values()]);
    const categorySlots = categories.flatMap((category, index): Slot[] => {
      return Array.from({ length: countByCategory[index] }, () => ({ category }));
    });

    const plan = this.spreadEvenly([...exactSlots, ...categorySlots]);

    return this.pool.length === 0 ? this.openGently(plan) : plan;
  }

  /** Alternates kinds of practice instead of running them in blocks. */
  private spreadEvenly(slots: Slot[]): Slot[] {
    const slotsByCategory = new Map<Category, Slot[]>();

    for (const slot of this.random.shuffle(slots)) {
      const group = slotsByCategory.get(slot.category) ?? [];
      slotsByCategory.set(slot.category, [...group, slot]);
    }

    const positionedSlots = [...slotsByCategory.values()].flatMap(group => {
      return group.map((slot, index) => ({ slot, position: (index + this.random.next()) / group.length }));
    });
    positionedSlots.sort((first, second) => first.position - second.position);

    return positionedSlots.map(({ slot }) => slot);
  }

  /** The very first questions should be easy to answer. */
  private openGently(plan: Slot[]): Slot[] {
    const openingLength = 8;
    const opening = plan.slice(0, openingLength);
    const isGentle = ({ category }: Slot) => category === 'recognition' || category === 'reading';
    const gentleSlots = opening.filter(isGentle);
    const otherSlots = opening.filter(slot => !isGentle(slot));

    return [...gentleSlots, ...otherSlots, ...plan.slice(openingLength)];
  }

  // Choosing questions

  createContext(): ExerciseContext {
    const { learner, library, random } = this;
    const knownSymbols = learner.introducedSymbols.filter(symbol => library.has(symbol));
    const recentWordTexts = this.asked.slice(-12).flatMap(asked => asked.wordText ?? []);

    return {
      library,
      random,
      knownSymbols: new Set(knownSymbols),
      levels: this.studyScope.levels.length > 0 ? this.studyScope.levels : [5],
      confusions: learner.confusions,
      traps: learner.traps,
      recentWordTexts: new Set(recentWordTexts),
      preferredReadings: learner.allPreferredReadings,
    };
  }

  chooseQuestion(slot: Slot): ChosenQuestion | null {
    const exercises = this.usableExercises.filter(exercise => {
      return slot.exerciseId ? exercise.id === slot.exerciseId : exercise.category === slot.category;
    });
    const candidates = this.listCandidates(this.pool, exercises, character => this.getSpacingFactor(character));

    return this.generateFrom(candidates);
  }

  /** Asks again about something that was missed, in a different way where possible. */
  chooseRetry({ symbol, skill, failedExerciseId }: RetryRequest): ChosenQuestion | null {
    const suitableExercises = this.usableExercises.filter(exercise => exercise.targetSkills.includes(skill));
    const otherExercises = suitableExercises.filter(exercise => exercise.id !== failedExerciseId);
    const exercises = otherExercises.length > 0 ? otherExercises : suitableExercises;
    const character = this.library.get(symbol);
    const candidates = this.listCandidates([character], exercises, () => 1);

    return this.generateFrom(candidates.filter(candidate => candidate.skill === skill));
  }

  /** Avoids asking about the same character again and again. */
  private getSpacingFactor({ symbol }: Character): number {
    const timesAsked = this.asked.filter(asked => asked.symbol === symbol).length;
    const wasJustAsked = this.asked.slice(-3).some(asked => asked.symbol === symbol);
    const recencyFactor = wasJustAsked ? 0.03 : 1;

    return 0.55 ** timesAsked * recencyFactor;
  }

  private getVarietyFactor(exercise: Exercise): number {
    const timesUsed = this.asked.filter(asked => asked.exerciseId === exercise.id).length;
    const wasJustUsed = this.asked.at(-1)?.exerciseId === exercise.id;

    return 0.6 ** timesUsed * (wasJustUsed ? 0.4 : 1);
  }

  private listCandidates(characters: Character[], exercises: Exercise[], getSpacing: (character: Character) => number): Candidate[] {
    const trainedSkills = new Set(exercises.flatMap(exercise => exercise.targetSkills));

    const charactersWithNeeds = characters.map(character => {
      const skills = this.getPracticedSkills(character).filter(skill => trainedSkills.has(skill));
      const spacing = getSpacing(character);
      const needs = skills.map(skill => ({ skill, need: this.getNeed(character, skill) * spacing }));
      const greatestNeed = Math.max(0, ...needs.map(({ need }) => need));

      return { character, needs, greatestNeed };
    });
    charactersWithNeeds.sort((first, second) => second.greatestNeed - first.greatestNeed);

    const exerciseFactors = new Map(exercises.map(exercise => {
      const frequency = FREQUENCY_WEIGHT[this.profile.exerciseFrequencies[exercise.id] ?? 'normal'];
      const effectiveness = 1 + clamp(this.learner.getEffectiveness(exercise.id) * 2, -0.4, 0.4);

      const preference = this.getPreferenceWeight(exercise.id);

      return [exercise, frequency * preference * effectiveness * this.getVarietyFactor(exercise)];
    }));

    const candidates: Candidate[] = [];

    for (const { character, needs } of charactersWithNeeds.slice(0, CLOSELY_CONSIDERED_CHARACTERS)) {
      for (const { skill, need } of needs) {
        const strength = this.learner.getStrength(character.symbol, skill, this.getNow());

        for (const exercise of exercises) {
          if (!exercise.targetSkills.includes(skill)) {
            continue;
          }

          const fit = this.getFit(exercise, strength) * this.getNovelty(exercise, strength);
          const suitability = need * fit * exerciseFactors.get(exercise)!;
          candidates.push({ exercise, character, skill, suitability });
        }
      }
    }

    return candidates.sort((first, second) => second.suitability - first.suitability);
  }

  /** Not every exercise suits every character, so this keeps trying until one yields a question. */
  private generateFrom(candidates: Candidate[]): ChosenQuestion | null {
    const context = this.createContext();
    const remaining = [...candidates];
    const attemptCount = Math.min(MOST_GENERATION_ATTEMPTS, remaining.length);

    for (let attempt = 0; attempt < attemptCount; attempt++) {
      const best = remaining.slice(0, CONSIDERED_CANDIDATES);
      const chosen = this.random.pickWeighted(best, candidate => candidate.suitability + 1e-6);
      remaining.splice(remaining.indexOf(chosen), 1);

      const { exercise, character, skill } = chosen;
      const difficulty = this.getQuestionDifficulty(character.symbol, skill);
      const question = exercise.generate(context, character, { skill, difficulty });

      if (question) {
        return { exercise, question };
      }
    }

    return null;
  }

  noteAsked({ exercise, question }: ChosenQuestion): void {
    const { symbol, skill, wordText } = question;
    this.asked.push({ symbol, skill, wordText, exerciseId: exercise.id });
  }
}
