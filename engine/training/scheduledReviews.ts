/** When a character is due again, by the memories that are really scheduled. docs/LEARNING.md lists them. */
import { getDisplayedReadings, type ContentLibrary } from '../content/ContentLibrary.ts';
import type { Character, ReadingKind, Script } from '../content/types.ts';
import type { Learner } from '../core/Learner.ts';
import type { WordProgress } from '../core/learnerData.ts';
import { getNextReviewTime, type Memory } from '../core/memory.ts';
import type { Skill } from '../core/skills.ts';
import { hasBeenRecalled, isHeldInMemory, isOnlyTraced } from './learningPlan.ts';

export const SKILL_BY_READING_KIND: Record<ReadingKind, Skill> = { on: 'onyomi', kun: 'kunyomi' };

/**
 * The on'yomi and the kun'yomi on the card are asked separately, until each was recalled and so was a
 * word that uses it. From then on that word keeps the reading alive.
 */
export function isReadingAskedAlone(learner: Learner, library: ContentLibrary, character: Character, kind: ReadingKind): boolean {
  const { symbol } = character;
  const reading = getDisplayedReadings(character, learner.getPreferredReadings(symbol))[kind];

  if (reading === null) {
    return false;
  }

  const isKeptAliveByWord = learner.shownWordsWith(symbol).some(progress => {
    return library.findWord(progress.text)?.kanjiReadings[symbol]?.reading === reading && isHeldInMemory(progress.reading);
  });

  return !isKeptAliveByWord || !isHeldInMemory(learner.getMemory(symbol, SKILL_BY_READING_KIND[kind]));
}

/** Skills that are asked on their own. The others grow with every question that uses them. */
export function listScheduledSkills(learner: Learner, library: ContentLibrary, symbol: string, script: Script, hasAudio: boolean): Skill[] {
  if (script !== 'kanji') {
    return ['recognition', 'writing'];
  }

  const meaningSkill = learner.getMemory(symbol, 'meaning') ? 'meaning' : 'recognition';
  const canReadAWord = learner.shownWordsWith(symbol).some(word => hasBeenRecalled(word.reading));

  const listening: Skill[] = hasAudio && canReadAWord ? ['listening'] : [];

  return [meaningSkill, 'writing', ...listening, ...listReadingsAskedAlone(learner, library, symbol)];
}

function listReadingsAskedAlone(learner: Learner, library: ContentLibrary, symbol: string): Skill[] {
  const character = library.find(symbol);
  const kinds: ReadingKind[] = ['on', 'kun'];

  if (!character || !hasBeenRecalled(learner.getMemory(symbol, 'meaning'))) {
    return [];
  }

  return kinds.filter(kind => isReadingAskedAlone(learner, library, character, kind)).map(kind => SKILL_BY_READING_KIND[kind]);
}

/** The earliest time anything about the character is due, or null when nothing was practised yet. */
export function getNextReviewOf(learner: Learner, library: ContentLibrary, symbol: string, script: Script, hasAudio: boolean): number | null {
  const skills = listScheduledSkills(learner, library, symbol, script, hasAudio);
  const memories = skills.flatMap(skill => learner.getMemory(symbol, skill) ?? []).filter(memory => !isOnlyTraced(memory));
  const characterTimes = memories.map((memory: Memory) => getNextReviewTime(memory, learner.getReviewPolicy([symbol])));
  const wordTimes = learner.shownWordsWith(symbol).filter(word => isCountedWith(learner, word, symbol)).flatMap(word => {
    // Words can teach dictionary entries outside any kana card's vocabulary. They return
    // in Words, not as a permanent overdue item that Start Learning could never ask.
    if (script !== 'kanji' && !library.isKanaCourseWord(word.text)) {
      return [];
    }
    return word.reading ? [getNextReviewTime(word.reading, learner.getReviewPolicy([...word.text], word.text))] : [];
  });
  const times = [...characterTimes, ...wordTimes];

  return times.length > 0 ? Math.min(...times) : null;
}

/** A word is counted once, with the first of its characters the learner has met. */
function isCountedWith(learner: Learner, word: WordProgress, symbol: string): boolean {
  const firstMetLetter = [...word.text].find(letter => learner.isIntroduced(letter));

  return firstMetLetter === undefined || firstMetLetter === symbol;
}
