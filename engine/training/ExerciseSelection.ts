/** Which exercises a session may use, and how much the learner's choices favour each. */
import type { Script } from '../content/types.ts';
import { clamp } from '../core/numbers.ts';
import { BALANCED_SHARES, type ExerciseFrequency } from '../core/profiles.ts';
import { ALL_EXERCISES } from '../exercises/index.ts';
import type { Exercise } from '../exercises/types.ts';
import { isCoreExercise, KANA_WRITING_WITHOUT_SOUND } from './learningPlan.ts';
import type { TrainingOptions } from './trainingOptions.ts';

const FREQUENCY_WEIGHT: Record<ExerciseFrequency, number> = { rarely: 0.35, normal: 1, often: 2.5 };
const LIKED_WEIGHT = 1.8;
const DISLIKED_WEIGHT = 0.3;

export class ExerciseSelection {
  private readonly options: TrainingOptions;
  private readonly script: Script;
  /** Follow the plan: each is asked when a memory is at its stage. */
  readonly planned: Exercise[];
  /** Extra exercises the learner likes, or asked to have often in this session type. */
  readonly favourites: Exercise[];
  /** Other extra exercises that take part because the learner started their kind, or because nothing planned is left. */
  readonly extras: Exercise[];

  constructor(options: TrainingOptions, script: Script) {
    this.options = options;
    this.script = script;

    const usable = ALL_EXERCISES.filter(exercise => this.isUsable(exercise));
    const inMix = usable.filter(({ category }) => options.profile.categoryShares[category] > 0);
    const extras = inMix.filter(exercise => !this.isPlanned(exercise));

    this.planned = inMix.filter(exercise => this.isPlanned(exercise));
    this.favourites = extras.filter(exercise => this.isFavourite(exercise.id));

    const needsExtras = options.includesExtraExercises === true || this.planned.length === 0;
    this.extras = needsExtras ? extras.filter(exercise => !this.favourites.includes(exercise)) : [];
  }

  /** The exercises the session type always includes, with how many questions each. */
  get exactCounts(): { exercise: Exercise; count: number }[] {
    const { exactQuestionCounts } = this.options.profile;

    return ALL_EXERCISES.flatMap(exercise => {
      const count = exactQuestionCounts[exercise.id] ?? 0;

      return count > 0 && this.isUsable(exercise) ? [{ exercise, count }] : [];
    });
  }

  /** The available mix after applying the learner's restrictions and any explicit counts. */
  get allCandidates(): Exercise[] {
    const exact = this.exactCounts.map(({ exercise }) => exercise);

    return exact.length > 0 ? exact : [...this.planned, ...this.favourites, ...this.extras];
  }

  get asksAboutWords(): boolean {
    return this.allCandidates.some(({ needsWords }) => needsWords === true);
  }

  get asksAboutEverydayWords(): boolean {
    return this.allCandidates.some(({ isAboutEverydayWords }) => isAboutEverydayWords === true);
  }

  get asksOnlyAboutEverydayWords(): boolean {
    return this.allCandidates.length > 0 && this.allCandidates.every(({ isAboutEverydayWords }) => isAboutEverydayWords === true);
  }

  /** Every kind of exercise here needs a word, so without words there is nothing to ask. */
  get asksOnlyAboutWords(): boolean {
    const aboutCharacters = this.allCandidates.filter(({ isAboutEverydayWords }) => !isAboutEverydayWords);

    return aboutCharacters.length > 0 && aboutCharacters.every(({ needsWords }) => needsWords === true);
  }

  private isPlanned({ id }: Exercise): boolean {
    const isKanaSubstitute = this.script !== 'kanji' && id === KANA_WRITING_WITHOUT_SOUND;

    return isCoreExercise(id, this.script) || isKanaSubstitute;
  }

  canPlan(exerciseId: string): boolean {
    return this.planned.some(({ id }) => id === exerciseId);
  }

  private isUsable(exercise: Exercise): boolean {
    const { profile, hasAudio, learner } = this.options;
    // Only a character check can advance this short consolidation turn. Leave tracing
    // and vocabulary to normal scheduled work, even in a writing-only profile.
    if (this.options.practiceTargets && (exercise.needsWords || exercise.isAboutEverydayWords || exercise.id === 'trace')) {
      return false;
    }
    // This comparison exercise deliberately uses both scripts. A kana lesson never does,
    // even when the learner has made the comparison a favourite or a required exercise.
    if (exercise.id === 'kana-pairs' && this.options.onlySymbols) {
      return false;
    }

    const { disabledExerciseIds, enabledSkills, recallShare } = profile;
    const isRecall = exercise.answerMode === 'recall';

    const suitsScript = exercise.scripts.includes(this.script);
    const isEnabled = !disabledExerciseIds.includes(exercise.id);
    const canBeHeard = hasAudio || !exercise.needsAudio;
    const trainsEnabledSkill = exercise.targetSkills.some(skill => enabledSkills.includes(skill));
    const suitsRecallShare = isRecall ? recallShare > 0 : recallShare < 100;
    // An exercise the session type always includes was chosen explicitly, so a dislike cannot drop it.
    const isAlwaysIncluded = (profile.exactQuestionCounts[exercise.id] ?? 0) > 0;
    const isExcludedByDislike = this.isDisliked(exercise.id)
      && learner.settings.exercises.dislikedHandling === 'exclude' && !isAlwaysIncluded;

    return suitsScript && isEnabled && canBeHeard && trainsEnabledSkill && suitsRecallShare && !isExcludedByDislike;
  }

  private isLiked(exerciseId: string): boolean {
    return this.options.learner.settings.exercises.liked.includes(exerciseId);
  }

  private isDisliked(exerciseId: string): boolean {
    return this.options.learner.settings.exercises.disliked.includes(exerciseId);
  }

  private isFavourite(exerciseId: string): boolean {
    return this.isLiked(exerciseId) || this.options.profile.exerciseFrequencies[exerciseId] === 'often';
  }

  /** 1 for an exercise that nothing speaks for or against. */
  getWeight(exercise: Exercise): number {
    const { learner, profile } = this.options;
    const frequency = FREQUENCY_WEIGHT[profile.exerciseFrequencies[exercise.id] ?? 'normal'];
    const effectiveness = 1 + clamp(learner.getEffectiveness(exercise.id) * 2, -0.4, 0.4);
    const categoryWeight = profile.categoryShares[exercise.category] / BALANCED_SHARES[exercise.category];

    return frequency * effectiveness * categoryWeight * this.getPreferenceWeight(exercise.id) * this.getRecallWeight(exercise);
  }

  private getPreferenceWeight(exerciseId: string): number {
    if (this.isLiked(exerciseId)) {
      return this.options.learner.settings.exercises.favorsLiked ? LIKED_WEIGHT : 1;
    }

    return this.isDisliked(exerciseId) ? DISLIKED_WEIGHT : 1;
  }

  /** The learner's balance between choosing and recalling. 50% favours neither. */
  private getRecallWeight(exercise: Exercise): number {
    const recallShare = this.options.profile.recallShare / 100;
    const modeShare = exercise.answerMode === 'recall' ? recallShare : 1 - recallShare;

    return 0.15 + 1.7 * modeShare;
  }
}
