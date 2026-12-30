/** The starting course is a way to choose the next script, not a second progress tracker. */
import { getStudyKanaRows, type KanaScript } from '../content/kanaRows.ts';
import type { Learner } from '../core/Learner.ts';

/**
 * Move forward at a session boundary, never during an introduction. Use the same learned
 * count as Lessons: neither seeing the last card nor exhausting today's allowance is enough.
 * A previously completed alphabet (e.g. on another device) needs no empty session.
 * Confirming "I already know" explicitly asks to move on, even for a manual plan.
 * Confirming a different script must not change the current manual selection.
 */
export function advanceStudyRoute(learner: Learner, confirmedAlphabet?: KanaScript): void {
  const study = learner.settings.study;
  if (study.followsKanaCourse !== true && study.script !== confirmedAlphabet) {
    return;
  }

  let script = study.script;
  const isLearned = (symbol: string) => learner.getProgress(symbol)?.learnedAt != null;
  while (script !== 'kanji') {
    const rows = getStudyKanaRows(script, study.kanaGroups);
    if (rows.length === 0 || !rows.every(row => row.symbols.every(isLearned))) {
      break;
    }

    script = script === 'hiragana' ? 'katakana' : 'kanji';
  }

  if (script !== study.script) {
    learner.changeSettings('study', { script, followsKanaCourse: study.followsKanaCourse === true && script !== 'kanji' });
  }
}
