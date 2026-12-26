/** Merging user-created lessons, session types and the ordered My list. */
import type { GeneralData, ListChange } from '../core/learnerData.ts';
import { createBuiltInProfiles, MY_LIST_ID, type TrainingProfile } from '../core/profiles.ts';
import { compareText, toCanonicalJson } from './syncOrdering.ts';

type Times = Record<string, number>;

function mergeTimes(local: Times = {}, other: Times = {}): Times {
  const merged = { ...local };

  for (const [id, time] of Object.entries(other)) {
    merged[id] = Math.max(time, merged[id] ?? 0);
  }

  return merged;
}

/**
 * Absent with a timestamp means deleted; absent without one means never seen. A deletion wins a
 * simultaneous edit. Files predating edit times have the lowest priority, but still contribute items.
 */
function mergeById<Entry extends { id: string }>(
  local: Entry[], other: Entry[], localTimes: Times = {}, otherTimes: Times = {},
): Entry[] {
  const localEntries = new Map(local.map(entry => [entry.id, entry]));
  const otherEntries = new Map(other.map(entry => [entry.id, entry]));
  const ids = new Set([...localEntries.keys(), ...otherEntries.keys()]);
  const merged: Entry[] = [];

  for (const id of [...ids].sort()) {
    const here = localEntries.get(id);
    const there = otherEntries.get(id);
    const hereTime = localTimes[id] ?? (here ? 0 : -1);
    const thereTime = otherTimes[id] ?? (there ? 0 : -1);
    let winner = hereTime > thereTime ? here : there;

    if (hereTime === thereTime) {
      // Compare the contents, not the order of keys chosen by a platform's JSON encoder.
      // My list membership is merged separately. It must not break a tie in the profile's name.
      const tieBreaker = (entry: Entry) => toCanonicalJson(id === MY_LIST_ID ? { ...entry, customSymbols: '' } : entry);
      winner = here && there ? (tieBreaker(here) >= tieBreaker(there) ? here : there) : undefined;
    }

    if (winner) {
      merged.push(winner);
    }
  }

  return merged;
}

function listEntries(general: GeneralData): Record<string, ListChange> {
  const changes = { ...general.listChanges };
  const symbols = general.profiles.find(profile => profile.id === MY_LIST_ID)?.customSymbols ?? '';

  // Give pre-sync lists a stable baseline without inventing a recent edit on every export.
  [...symbols].forEach((symbol, position) => {
    changes[symbol] ??= { changedAt: 0, position };
  });

  return changes;
}

/** Removal wins a tie. Among two versions of a retained symbol, use its latest explicit order. */
function prefersChange(change: ListChange, existing?: ListChange): boolean {
  if (!existing || change.changedAt !== existing.changedAt) {
    return !existing || change.changedAt > existing.changedAt;
  }

  if (change.position === null || existing.position === null) {
    return change.position === null;
  }

  const orderDifference = (change.orderedAt ?? change.changedAt) - (existing.orderedAt ?? existing.changedAt);

  return orderDifference === 0 ? change.position < existing.position : orderDifference > 0;
}

function mergeList(local: GeneralData, other: GeneralData, profiles: TrainingProfile[]): Record<string, ListChange> {
  const merged = listEntries(local);

  for (const [symbol, change] of Object.entries(listEntries(other))) {
    if (prefersChange(change, merged[symbol])) {
      merged[symbol] = change;
    }
  }

  const listIndex = profiles.findIndex(profile => profile.id === MY_LIST_ID);
  if (listIndex >= 0) {
    const symbols = Object.keys(merged).filter(symbol => merged[symbol].position !== null);
    symbols.sort((first, second) => {
      const firstChange = merged[first];
      const secondChange = merged[second];
      const firstTime = firstChange.orderedAt ?? firstChange.changedAt;
      const secondTime = secondChange.orderedAt ?? secondChange.changedAt;

      return firstTime - secondTime || firstChange.position! - secondChange.position! || compareText(first, second);
    });
    profiles[listIndex] = { ...profiles[listIndex], customSymbols: symbols.join('') };
  }

  return merged;
}

export function mergeCollections(local: GeneralData, other: GeneralData): Partial<GeneralData> {
  const defaults = createBuiltInProfiles();
  const builtInIds = new Set(defaults.map(profile => profile.id));
  const builtIns = local.profiles.filter(profile => builtInIds.has(profile.id));
  const custom = (general: GeneralData) => general.profiles.filter(profile => !builtInIds.has(profile.id));
  const profiles = [
    ...builtIns,
    ...mergeById(custom(local), custom(other), local.profileChangedAt, other.profileChangedAt),
  ];
  const listChanges = mergeList(local, other, profiles);
  const decks = mergeById(local.decks, other.decks, local.deckChangedAt, other.deckChangedAt);

  if (profiles.length === 0) {
    profiles.push(...defaults);
  }

  return {
    profiles,
    activeProfileId: profiles.some(profile => profile.id === local.activeProfileId) ? local.activeProfileId : profiles[0].id,
    decks,
    deckChangedAt: local.deckChangedAt || other.deckChangedAt ? mergeTimes(local.deckChangedAt, other.deckChangedAt) : undefined,
    profileChangedAt: local.profileChangedAt || other.profileChangedAt ? mergeTimes(local.profileChangedAt, other.profileChangedAt) : undefined,
    listChanges: Object.keys(listChanges).length > 0 ? listChanges : undefined,
  };
}
