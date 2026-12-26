import type { Script } from '../content/types.ts';
import type { TrainingProfile } from '../core/profiles.ts';

/**
 * A voluntary drill must work immediately after a review, when nothing is due. Give it explicit
 * blocks instead of asking the scheduler which skills need work. This never modifies a saved mix.
 */
export function focusedExercises(profile: TrainingProfile, focus: string, script: Script, count: number, audio: boolean): TrainingProfile {
  const kanji = script === 'kanji';
  const recognition = kanji ? 'kanji-meaning' : 'kana-romaji';
  const exercises: Record<string, string[]> = {
    characters: kanji ? [recognition, 'on-choice', 'kun-choice'] : [recognition, 'romaji-kana'],
    listening: kanji ? ['listen-kanji', 'listen-meaning', 'listen-type'] : ['listen-kana'],
    handwriting: kanji || !audio ? ['write-meaning'] : ['write-kana-sound', 'write-meaning'],
    difficult: [recognition, kanji ? 'type-meaning' : 'type-romaji', 'write-meaning'],
  };
  const ids = exercises[focus];
  if (!ids) return profile;
  const exactQuestionCounts = Object.fromEntries(ids.map((id, index) =>
    [id, Math.floor(count / ids.length) + (index < count % ids.length ? 1 : 0)]));
  return {
    ...profile, recallShare: 50, exactQuestionCounts,
    disabledExerciseIds: profile.disabledExerciseIds.filter(id => !ids.includes(id)),
  };
}
