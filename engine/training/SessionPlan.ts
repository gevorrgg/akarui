/**
 * Turns what is waiting into a session: at most three kinds of exercise, in blocks from easy to hard,
 * with new words shown right before the first block that asks about them.
 */
import { isDerivedKana } from '../content/kanaRows.ts';
import type { Character, Word } from '../content/types.ts';
import { divideProportionally, sum } from '../core/numbers.ts';
import type { TrainingProfile } from '../core/profiles.ts';
import type { RandomSource } from '../core/random.ts';
import type { Exercise } from '../exercises/types.ts';
import type { ExerciseSelection } from './ExerciseSelection.ts';
import { FAVOURITE_BLOCK_SHARE, listCoreExerciseIds, MOST_EXERCISE_TYPES, UNFAVOURED_LIKED_CHANCE, writingShareLimit } from './learningPlan.ts';
import type { NewMaterial } from './NewMaterial.ts';
import type { QuestionPicker } from './QuestionPicker.ts';
import type { SessionScope } from './SessionScope.ts';
import type { StudyAgenda, StudyEntry } from './StudyAgenda.ts';

export interface SessionBlock {
  exercise: Exercise;
  questionCount: number;
  /** Distinct available slots, including any beyond this session's budget. */
  capacity: number;
  newWords: Word[];
  newEverydayWords: Word[];
}

/** A deliberately selected exercise may practise each target up to three times. */
export const MOST_TIMES_IN_CHOSEN_EXERCISE = 3;

export interface SessionPlanOptions {
  profile: TrainingProfile;
  scope: SessionScope;
  selection: ExerciseSelection;
  agenda: StudyAgenda;
  picker: QuestionPicker;
  newMaterial: NewMaterial;
  random: RandomSource;
  favorsLiked: boolean;
  questionCount: number;
  waitingOnly: boolean;
}

/** Beyond this many waiting questions, one kind of exercise is not more urgent than another. */
const MOST_COUNTED_ENTRIES = 12;
const NEED_OF_NEW_MATERIAL = 1.5;

interface PlannedCount {
  exercise: Exercise;
  count: number;
}

export function planSession(options: SessionPlanOptions): SessionBlock[] {
  const { selection } = options;
  const exactCounts = selection.exactCounts;
  const plannedCounts = exactCounts.length > 0
    ? planAroundExactCounts(options, exactCounts)
    : planByNeed(options, practiceBudget(options), MOST_EXERCISE_TYPES);

  const available = limitToAvailableQuestions(options, plannedCounts);
  const blocks = orderFromEasyToHard(options, available.filter(({ count }) => count > 0)).map(({ exercise, count, capacity }): SessionBlock => {
    return { exercise, capacity, questionCount: count, newWords: [], newEverydayWords: [] };
  });

  return placeWordCards(blocks, options.newMaterial);
}

/** A budget is a ceiling, not a promise to ask about the same sign repeatedly.
 * Count distinct stage targets before publishing a denominator. When more than one
 * exercise can satisfy a review, assign it once, to its first selected exercise. */
function limitToAvailableQuestions(options: SessionPlanOptions, counts: PlannedCount[]) {
  const { agenda, selection, newMaterial, picker, waitingOnly } = options;
  const entries = agenda.entries.filter(entry => !waitingOnly || entry.isWaiting);
  const exercises = counts.map(({ exercise }) => exercise);
  const capacities = exercises.map(exercise => {
    const scheduled = new Set(entries.filter(entry => isAskedFirstBy(entry, exercise, exercises)).map(entry => {
      const choice = entry.choices.find(choice => choice.exerciseId === exercise.id)!;
      return choice.wordText ?? entry.id;
    })).size;
    const requested = selection.exactCounts.some(choice => choice.exercise === exercise);
    const extra = !selection.canPlan(exercise.id);
    if (requested || extra) {
      const repetitions = requested && !exercise.needsWords ? MOST_TIMES_IN_CHOSEN_EXERCISE : 1;
      const limit = Math.ceil(options.questionCount / repetitions) + newMaterial.characters.length;
      const subjects = exercise.isAboutEverydayWords ? scheduled + newMaterial.everydayWords.length
        : picker.countEligibleTargets(exercise, newMaterial, limit);
      // With no alternative target, consecutive repeats would just rehearse
      // the answer on screen (and may no longer be possible at the new difficulty).
      return subjects === 1 ? 1 : subjects * repetitions;
    }
    return scheduled + countExpectedQuestions(options, exercise);
  });
  const assigned = counts.map(({ count }, index) => Math.min(count, capacities[index]));
  let remaining = sum(counts.map(block => block.count)) - sum(assigned);
  return counts.map(({ exercise }, index) => {
    const addition = Math.min(remaining, capacities[index] - assigned[index]);
    remaining -= addition;
    return { exercise, capacity: capacities[index], count: assigned[index] + addition };
  });
}

/** A marked row needs one graded sound and, where scheduled, one writing question per
 * new sign. Leave room for outstanding reviews, not filler just to reach the usual length.
 * Exact exercise counts, retries and sessions without new characters have their own budget. */
function practiceBudget({ questionCount, newMaterial, scope, agenda, selection }: SessionPlanOptions): number {
  const { characters } = newMaterial;
  if (!characters.length || !characters.every(character => isDerivedKana(character.symbol))) {
    return questionCount;
  }

  const waiting = agenda.entries.filter(entry => entry.isWaiting).length;
  const writing = characters.filter(character => selection.canPlan('trace') && scope.getPracticedSkills(character).includes('writing'));

  return Math.min(questionCount, waiting + characters.length + writing.length);
}

/** The learner's exact counts come first and are never cut. Other kinds only fill what they leave. */
function planAroundExactCounts(options: SessionPlanOptions, exactCounts: PlannedCount[]): PlannedCount[] {
  const remainingCount = Math.max(0, options.questionCount - sum(exactCounts.map(({ count }) => count)));

  if (remainingCount === 0) {
    return exactCounts;
  }

  const freeTypeCount = MOST_EXERCISE_TYPES - exactCounts.length;
  const exactExercises = exactCounts.map(({ exercise }) => exercise);
  const others = freeTypeCount > 0 ? planByNeed(options, remainingCount, freeTypeCount, exactExercises) : [];

  if (others.length > 0) {
    return [...exactCounts, ...others];
  }

  const additions = divideProportionally(remainingCount, exactCounts.map(({ count }) => count));

  return exactCounts.map(({ exercise, count }, index) => ({ exercise, count: count + additions[index] }));
}

function planByNeed(options: SessionPlanOptions, questionCount: number, mostTypes: number, excluded: Exercise[] = []): PlannedCount[] {
  const favourite = options.waitingOnly || options.scope.isConsolidating ? null : chooseFavourite(options, excluded);
  const favouriteCount = favourite ? Math.max(1, Math.round(questionCount * FAVOURITE_BLOCK_SHARE)) : 0;
  const mostOtherTypes = favourite ? mostTypes - 1 : mostTypes;
  const exercises = chooseExercises(options, mostOtherTypes, favourite ? [...excluded, favourite] : excluded);

  if (exercises.length === 0) {
    return favourite ? [{ exercise: favourite, count: questionCount }] : [];
  }

  const counts = divideQuestions(options, exercises, questionCount - favouriteCount);

  return favourite ? [...counts, { exercise: favourite, count: favouriteCount }] : counts;
}

/** One liked extra exercise that has something to ask, if it is its turn. */
function chooseFavourite(options: SessionPlanOptions, excluded: Exercise[]): Exercise | null {
  const { selection, random, favorsLiked } = options;
  const isItsTurn = favorsLiked || random.next() < UNFAVOURED_LIKED_CHANCE;
  const possible = selection.favourites.filter(exercise => !excluded.includes(exercise) && canAskAnything(options, exercise));

  return isItsTurn && possible.length > 0 ? random.pickWeighted(possible, exercise => selection.getWeight(exercise)) : null;
}

function canAskAnything({ picker, newMaterial }: SessionPlanOptions, exercise: Exercise): boolean {
  const hasNewMaterial = listNewMaterialFor(exercise, newMaterial).length > 0;

  return hasNewMaterial || picker.canAsk(exercise);
}

function listNewMaterialFor(exercise: Exercise, { characters, words, everydayWords }: NewMaterial): (Character | Word)[] {
  if (exercise.isAboutEverydayWords) {
    return everydayWords;
  }

  return exercise.needsWords ? words : characters;
}

// Which kinds of exercise

function chooseExercises(options: SessionPlanOptions, mostTypes: number, excluded: Exercise[]): Exercise[] {
  const { selection, agenda } = options;
  const isAllowed = (exercise: Exercise) => !excluded.includes(exercise);
  const planned = selection.planned.filter(isAllowed);
  const chosen = planned.filter(({ id }) => listExercisesForNewMaterial(options).includes(id)).slice(0, mostTypes);

  const waitingEntries = agenda.entries.filter(entry => entry.isWaiting);
  addMostNeeded(options, chosen, [...planned, ...selection.extras.filter(isAllowed)], waitingEntries, mostTypes);
  // Few or no reviews are waiting: practise what comes next.
  if (!options.waitingOnly) addMostNeeded(options, chosen, planned, agenda.entries, mostTypes);

  return chosen;
}

function listExercisesForNewMaterial(options: SessionPlanOptions): string[] {
  const { newMaterial, scope } = options;

  if (newMaterial.characters.length > 0) {
    if (scope.script === 'kanji') {
      return ['kanji-meaning', 'trace'];
    }

    const startsWithRecall = options.selection.canPlan('type-romaji') && isDerivedKana(newMaterial.characters[0].symbol);

    return [startsWithRecall ? 'type-romaji' : 'kana-romaji', 'trace'];
  }

  if (newMaterial.everydayWords.length > 0) {
    return ['everyday-word-meaning', 'everyday-word-recall'];
  }

  if (newMaterial.words.length > 0) {
    const easyExerciseId = countWordsToComplete(options) > 0 ? 'missing-kanji' : 'reading-in-word';

    return scope.script === 'kanji' ? [easyExerciseId, 'type-word'] : ['read-kana-word'];
  }

  return [];
}

function countWordsToComplete({ newMaterial, agenda }: SessionPlanOptions): number {
  return newMaterial.words.filter(word => agenda.findConfusableKanji(word) !== undefined).length;
}

/** Adds the kind with the most urgent questions, then the one with the most among the rest, and so on. */
function addMostNeeded(options: SessionPlanOptions, chosen: Exercise[], candidates: Exercise[], entries: StudyEntry[], mostTypes: number): void {
  while (chosen.length < mostTypes) {
    const uncovered = entries.filter(entry => !entry.choices.some(({ exerciseId }) => chosen.some(({ id }) => id === exerciseId)));
    const scored = candidates.filter(exercise => !chosen.includes(exercise)).map(exercise => {
      return { exercise, score: scoreExercise(options, exercise, uncovered) };
    });
    const [best] = scored.toSorted((first, second) => second.score - first.score);

    if (!best || best.score <= 0) {
      return;
    }

    chosen.push(best.exercise);
  }
}

function scoreExercise(options: SessionPlanOptions, exercise: Exercise, entries: StudyEntry[]): number {
  const { selection, picker, profile, random } = options;
  const isExtra = selection.extras.includes(exercise);
  const needs = isExtra
    ? picker.listNeeds(exercise)
    : entries.filter(entry => entry.choices.some(({ exerciseId }) => exerciseId === exercise.id))
      .map(({ need }) => options.scope.isConsolidating ? Math.max(need, 0.5) : need);
  const expectedNeeds = Array.from({ length: countExpectedQuestions(options, exercise) }, () => NEED_OF_NEW_MATERIAL);

  const mostUrgent = [...needs, ...expectedNeeds].toSorted((first, second) => second - first).slice(0, MOST_COUNTED_ENTRIES);
  const urgency = profile.adaptsToWeakSkills ? sum(mostUrgent) : mostUrgent.filter(need => need > 0).length;
  const variety = isExtra ? 0.6 + 0.8 * random.next() : 1;

  return urgency * selection.getWeight(exercise) * variety;
}

/** How many questions of this kind the new material will need, once it has been shown. */
function countExpectedQuestions(options: SessionPlanOptions, exercise: Exercise): number {
  const { newMaterial, scope, selection } = options;
  const isExtra = selection.extras.includes(exercise);
  const characterExerciseIds = scope.script === 'kanji' ? ['kanji-meaning', 'trace', 'type-meaning'] : ['kana-romaji', 'trace', 'type-romaji'];

  if (exercise.isAboutEverydayWords) {
    return newMaterial.everydayWords.length;
  }

  if (exercise.id === 'kana-romaji' && selection.canPlan('type-romaji')) {
    // A voiced or half-voiced sign starts directly with recall after its card.
    return newMaterial.characters.filter(character => !isDerivedKana(character.symbol)).length;
  }

  if (characterExerciseIds.includes(exercise.id) || (isExtra && !exercise.needsWords)) {
    return newMaterial.characters.length;
  }

  if (exercise.id === 'missing-kanji') {
    return countWordsToComplete(options);
  }

  const isWordExercise = ['reading-in-word', 'type-word', 'read-kana-word'].includes(exercise.id) || (isExtra && exercise.needsWords);

  return isWordExercise ? newMaterial.words.length : 0;
}

// How many questions of each

function divideQuestions(options: SessionPlanOptions, exercises: Exercise[], questionCount: number): PlannedCount[] {
  const { agenda, selection, picker } = options;
  const waitingEntries = agenda.entries.filter(entry => entry.isWaiting);
  const waitingCounts = exercises.map(exercise => {
    const isExtra = selection.extras.includes(exercise);
    const waiting = isExtra ? picker.listNeeds(exercise) : waitingEntries.filter(entry => isAskedFirstBy(entry, exercise, exercises));

    return waiting.length + countExpectedQuestions(options, exercise);
  });
  const totalWaiting = sum(waitingCounts);
  const isWriting = exercises.map(({ category }) => category === 'writing');
  const isReadingWaiting = waitingCounts.some((count, index) => count > 0 && !isWriting[index]);

  if (totalWaiting === 0) {
    const evenCounts = divideProportionally(questionCount, exercises.map(() => 1));

    return exercises.map((exercise, index) => ({ exercise, count: evenCounts[index] }));
  }

  if (!isReadingWaiting || !isWriting.includes(true)) {
    const counts = divideByWaiting(questionCount, waitingCounts);

    return exercises.map((exercise, index) => ({ exercise, count: counts[index] }));
  }

  // Writing gets its share at most, so that trouble with it never crowds out reading.
  const writingWaiting = waitingCounts.map((count, index) => isWriting[index] ? count : 0);
  const readingWaiting = waitingCounts.map((count, index) => isWriting[index] ? 0 : count);
  // A single remaining voiced sound has a budget of two. Rounding the cap down to zero
  // would leave it permanently without its first graded writing question in that lesson.
  const mostWriting = questionCount === 2 ? 1 : Math.floor(questionCount * getMostWritingShare(options));
  const proportionalWriting = Math.round(questionCount * sum(writingWaiting) / totalWaiting);
  const writingCount = Math.min(proportionalWriting, mostWriting);
  const writingCounts = divideByWaiting(writingCount, writingWaiting);
  const readingCounts = divideByWaiting(questionCount - writingCount, readingWaiting);

  return exercises.map((exercise, index) => ({ exercise, count: writingCounts[index] + readingCounts[index] }));
}

/** A session type that is mostly about writing, such as Handwriting, keeps the share the learner gave it. */
function getMostWritingShare({ profile, scope }: SessionPlanOptions): number {
  const totalShare = sum(Object.values(profile.categoryShares));

  return Math.max(writingShareLimit(scope.script), profile.categoryShares.writing / totalShare);
}

/** What is waiting first. Questions beyond that are extra practice in the same proportion. */
function divideByWaiting(questionCount: number, waitingCounts: number[]): number[] {
  const hasEnoughWaiting = sum(waitingCounts) >= questionCount;
  const counts = hasEnoughWaiting ? divideProportionally(questionCount, waitingCounts) : waitingCounts;
  const extraPractice = divideProportionally(questionCount - sum(counts), waitingCounts);

  return counts.map((count, index) => count + extraPractice[index]);
}

function isAskedFirstBy(entry: StudyEntry, exercise: Exercise, exercises: Exercise[]): boolean {
  const firstChoice = entry.choices.find(({ exerciseId }) => exercises.some(({ id }) => id === exerciseId));

  return firstChoice?.exerciseId === exercise.id;
}

// Order

function orderFromEasyToHard<Block extends PlannedCount>({ scope }: SessionPlanOptions, plannedCounts: Block[]): Block[] {
  const stageOrder = listCoreExerciseIds(scope.script);

  return plannedCounts.toSorted(({ exercise: first }, { exercise: second }) => {
    return first.cognitiveLoad - second.cognitiveLoad || stageOrder.indexOf(first.id) - stageOrder.indexOf(second.id);
  });
}

function placeWordCards(blocks: SessionBlock[], { words, everydayWords }: NewMaterial): SessionBlock[] {
  const firstWordBlock = blocks.find(({ exercise }) => exercise.needsWords);

  if (firstWordBlock) {
    firstWordBlock.newWords = words;
  }

  const firstEverydayBlock = blocks.find(({ exercise }) => exercise.isAboutEverydayWords);

  if (firstEverydayBlock) {
    firstEverydayBlock.newEverydayWords = everydayWords;
  }

  return blocks;
}
