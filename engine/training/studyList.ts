/**
 * "My list": the kanji the learner chose, one by one or as whole lessons. It is a session type of its own, and
 * its kanji are also the next new ones in ordinary sessions, whatever their level.
 */
import { createProfile, MY_LIST_ID } from '../core/profiles.ts';
import type { Learner } from '../core/Learner.ts';

export { MY_LIST_ID };

export function listChosenSymbols(learner: Learner): string[] {
  const myList = learner.profiles.find(({ id }) => id === MY_LIST_ID);

  return [...new Set(myList?.customSymbols ?? '')];
}

/** Creates the list with the first kanji. Progress is never touched. */
export function saveChosenSymbols(learner: Learner, symbols: string[], now: number): void {
  const list = learner.profiles.find(({ id }) => id === MY_LIST_ID) ?? createProfile({
    id: MY_LIST_ID, name: 'My list', description: 'The kanji you collected', source: 'custom', adaptsToWeakSkills: true,
  });

  learner.saveProfile({ ...list, customSymbols: [...new Set(symbols)].join('') }, now);
}
