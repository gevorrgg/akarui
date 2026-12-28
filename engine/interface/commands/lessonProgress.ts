/** A chapter may mix different units. Never add a word to a character denominator. */
import { getStudyKanaRows } from '../../content/kanaRows.ts';
import { listChosenSymbols } from '../../training/studyList.ts';
import type { EngineContext } from '../EngineContext.ts';
import { readLibrary } from './lessonCatalogue.ts';

export function libraryProgress(name: string, learned: number, total: number, unit: string) {
  return {
    label: name ? name + ' · ' + learned + '/' + total : learned + ' / ' + total,
    fraction: total ? learned / total : 0,
    explanation: 'Learned ' + unit + ' in this library. Each entry counts once, even when it appears in several lessons.',
  };
}

/** Custom session types specify their own order, independently of the JLPT level selection. */
export function selectedKanji(context: EngineContext) {
  const profile = context.requireLearner().activeProfile;
  if (profile.source !== 'custom') return;
  return [...new Set(profile.customSymbols)].filter(symbol => context.library.getLevel(symbol) !== undefined);
}

/** Follow the configured sequence, not the level of a review, a bookmark, or a manual lesson. */
export function courseProgress(context: EngineContext) {
  const learner = context.requireLearner();
  const { script, levels, kanaGroups, followsKanaCourse } = learner.settings.study;
  const learned = (sign: string) => learner.getProgress(sign)?.learnedAt != null;
  if (script !== 'kanji') {
    const signs = getStudyKanaRows(script, kanaGroups).flatMap(row => row.symbols);
    const count = signs.filter(learned).length;
    const name = script === 'hiragana' ? 'Hiragana' : 'Katakana';
    return {
      ...libraryProgress(name, count, signs.length, 'kana'),
      explanation: (followsKanaCourse ? 'Automatic course' : 'Selected alphabet') +
        ': learned sounds in the enabled groups. Words are counted separately.',
    };
  }
  const custom = selectedKanji(context);
  if (custom) return libraryProgress(learner.activeProfile.name, custom.filter(learned).length, custom.length, 'kanji');
  const chosen = listChosenSymbols(learner);
  if (chosen.some(sign => !learner.isIntroduced(sign))) {
    return libraryProgress('My List', chosen.filter(learned).length, chosen.length, 'kanji');
  }
  const selected = readLibrary(context).levels.filter(stage => levels.includes(stage.level));
  const stages = selected.map(stage => {
    const signs = context.library.getSymbolsOfLevel(stage.level);
    return { name: stage.name, learned: signs.filter(learned).length, total: signs.length };
  });
  const active = stages.find(stage => stage.learned < stage.total);
  if (active) {
    const fraction = active.learned / active.total;
    return {
      label: active.name + ' · ' + Math.floor(100 * fraction) + '%', fraction,
      explanation: active.learned + ' of ' + active.total + ' kanji learned in this Akarui stage. ' +
        'Words are separate. This is not an estimate of JLPT exam readiness.',
    };
  }
  if (!stages.length || chosen.some(sign => !learned(sign))) {
    return libraryProgress('My List', chosen.filter(learned).length, chosen.length, 'kanji');
  }
  return { label: 'Selected stages complete', fraction: 1,
    explanation: 'All kanji in the selected stages are learned. Word lessons and scheduled reviews remain available.' };
}
