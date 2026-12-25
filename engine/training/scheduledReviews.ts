/** When a character is due again, by the memories that are really scheduled. docs/LEARNING.md lists them. */
import type { Script } from '../content/types.ts';
import type { Learner } from '../core/Learner.ts';
import type { WordProgress } from '../core/learnerData.ts';
import { getNextReviewTime, type Memory } from '../core/memory.ts';
import type { Skill } from '../core/skills.ts';
import { hasBeenRecalled, isOnlyTraced } from './learningPlan.ts';

/** Skills that are asked on their own. The others grow with every question that uses them. */
export function listScheduledSkills(learner: Learner, symbol: string, script: Script, hasAudio: boolean): Skill[] {
  if (script !== 'kanji') {
    return ['recognition', 'writing'];
  }

  const meaningSkill = learner.getMemory(symbol, 'meaning') ? 'meaning' : 'recognition';
  const canReadAWord = learner.shownWordsWith(symbol).some(word => hasBeenRecalled(word.reading));

  return hasAudio && canReadAWord ? [meaningSkill, 'writing', 'listening'] : [meaningSkill, 'writing'];
}

/** The earliest time anything about the character is due, or null when nothing was practised yet. */
export function getNextReviewOf(learner: Learner, symbol: string, script: Script, hasAudio: boolean): number | null {
  const skills = listScheduledSkills(learner, symbol, script, hasAudio);
  const memories = skills.flatMap(skill => learner.getMemory(symbol, skill) ?? []).filter(memory => !isOnlyTraced(memory));
  const characterTimes = memories.map((memory: Memory) => getNextReviewTime(memory, learner.getReviewPolicy([symbol])));
  const wordTimes = learner.shownWordsWith(symbol).filter(word => isCountedWith(learner, word, symbol)).flatMap(word => {
    return word.reading ? [getNextReviewTime(word.reading, learner.getReviewPolicy([...word.text]))] : [];
  });
  const times = [...characterTimes, ...wordTimes];

  return times.length > 0 ? Math.min(...times) : null;
}

/** A word is counted once, with the first of its characters the learner has met. */
function isCountedWith(learner: Learner, word: WordProgress, symbol: string): boolean {
  const firstMetLetter = [...word.text].find(letter => learner.isIntroduced(letter));

  return firstMetLetter === undefined || firstMetLetter === symbol;
}
