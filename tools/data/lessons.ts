/**
 * Divides the kanji of a level into lessons: small groups with something in common, each kanji in exactly
 * one. N5 to N2 were put together by hand. N1 and beyond are grouped by the topics of
 * engine/content/deckTopics.ts, and what fits no topic by its radical, "Hand 手", or by another part it
 * shares. Only kanji without a common part are left for "More Kanji".
 */
import { DECK_TOPICS, type DeckTopic } from '../../engine/content/deckTopics.ts';
import type { Character, KanjiLevel, Lesson } from '../../engine/content/types.ts';
import { CURATED_LESSONS } from './curatedLessons.ts';
import { BARE_STROKES, PART_NAMES } from './partNames.ts';

const SMALLEST_LESSON = 3;
/** N1 and beyond hold thousands of kanji for advanced learners. Larger lessons keep their lists readable. */
const LARGEST_ADVANCED_LESSON = 12;

/** Parts so plain that sharing one says nothing about two kanji. */
const PLAIN_PARTS = [...BARE_STROKES, ...'一二亠冖冂'];

/** Kanji of one level with something in common, before they are divided into lessons. */
interface KanjiGroup {
  name: string;
  topic: string | null;
  members: Character[];
}

function normalize(meaning: string): string {
  return meaning.toLowerCase().replace(/\(.*?\)/gu, '').replace(/^to /u, '').trim();
}

/** The topic of the first meaning that belongs to one: 田 "rice field" is a field, not food. */
function findTopic(character: Character): DeckTopic | undefined {
  for (const meaning of character.meanings.map(normalize)) {
    const topic = DECK_TOPICS.find(({ keywords }) => keywords.includes(meaning));

    if (topic) {
      return topic;
    }
  }

  return undefined;
}

/** Parts of about the same size, in the given order. */
function divideEvenly<Entry>(entries: Entry[], largestSize: number): Entry[][] {
  const partCount = Math.ceil(entries.length / largestSize);

  return Array.from({ length: partCount }, (_, part) => {
    return entries.slice(Math.round(part * entries.length / partCount), Math.round((part + 1) * entries.length / partCount));
  });
}

/** The topic of at least half the kanji of a lesson, so that searching for the topic finds the lesson. */
function findSharedTopic(members: Character[]): string | null {
  const [largest] = [...Map.groupBy(members, findTopic)]
    .filter(([topic]) => topic !== undefined)
    .toSorted(([, first], [, second]) => second.length - first.length);

  return largest && largest[1].length * 2 >= members.length ? largest[0]!.id : null;
}

function createCuratedLessons(level: KanjiLevel, characters: Character[]): Lesson[] {
  const lessons = CURATED_LESSONS[level]!;
  const inLessons = lessons.flatMap(({ symbols }) => [...symbols]);
  const inLevel = characters.map(({ symbol }) => symbol);
  const isComplete = inLessons.toSorted().join('') === inLevel.toSorted().join('');

  if (!isComplete) {
    const missing = inLevel.filter(symbol => !inLessons.includes(symbol)).join('');
    throw new Error(`Each kanji of level ${level} must be in exactly one curated lesson. Missing: ${missing || 'none, so one is listed twice or belongs to another level'}.`);
  }

  return lessons.map(({ name, symbols }, index) => {
    const members = characters.filter(({ symbol }) => symbols.includes(symbol));

    return { id: `lesson-${level}-${index + 1}`, level, name, symbols, topic: findSharedTopic(members) };
  });
}

/** "Hand 手": the name of the shared part and its shape. Undefined for a part that explains nothing. */
function namePartGroup(part: string): string | undefined {
  const [name] = (PART_NAMES[part] ?? '').split(',');

  return name === '' || PLAIN_PARTS.includes(part) ? undefined : `${name[0].toUpperCase()}${name.slice(1)} ${part}`;
}

function groupByTopic(characters: Character[]): KanjiGroup[] {
  return [...Map.groupBy(characters, findTopic)].flatMap(([topic, members]) => {
    return topic && members.length >= SMALLEST_LESSON ? [{ name: topic.name, topic: topic.id, members }] : [];
  });
}

function groupByRadical(characters: Character[]): KanjiGroup[] {
  return [...Map.groupBy(characters, ({ radical }) => namePartGroup(radical))].flatMap(([name, members]) => {
    return name && members.length >= SMALLEST_LESSON ? [{ name, topic: null, members }] : [];
  });
}

/** Takes the part that the most kanji share, then the one that the most of the rest share, and so on. */
function groupBySharedPart(characters: Character[]): KanjiGroup[] {
  const groups: KanjiGroup[] = [];
  let ungrouped = characters;

  while (true) {
    const namesWithMembers = ungrouped.flatMap(character => {
      const names = new Set(character.components.flatMap(part => namePartGroup(part) ?? []));

      return [...names].map(name => ({ name, character }));
    });
    const [largest] = [...Map.groupBy(namesWithMembers, ({ name }) => name)].toSorted(([, first], [, second]) => second.length - first.length);

    if (!largest || largest[1].length < SMALLEST_LESSON) {
      return groups;
    }

    const [name, entries] = largest;
    groups.push({ name, topic: null, members: entries.map(({ character }) => character) });
    ungrouped = leaveOutGrouped(ungrouped, groups);
  }
}

/** Kanji filed under 手 and kanji that only contain it belong together. */
function mergeSameNames(groups: KanjiGroup[]): KanjiGroup[] {
  return [...Map.groupBy(groups, ({ name }) => name)].map(([name, sameName]) => {
    return { name, topic: sameName[0].topic, members: sameName.flatMap(({ members }) => members) };
  });
}

function leaveOutGrouped(characters: Character[], groups: KanjiGroup[]): Character[] {
  const grouped = new Set(groups.flatMap(({ members }) => members));

  return characters.filter(character => !grouped.has(character));
}

/** @param characters In the order they are best learned in, so that lessons with the earliest kanji come first. */
function createAdvancedLessons(level: KanjiLevel, characters: Character[]): Lesson[] {
  const topicGroups = groupByTopic(characters);
  const withoutTopic = leaveOutGrouped(characters, topicGroups);
  const radicalGroups = groupByRadical(withoutTopic);
  const withoutCommonRadical = leaveOutGrouped(withoutTopic, radicalGroups);
  const partGroups = groupBySharedPart(withoutCommonRadical);
  const others = { name: 'More Kanji', topic: null, members: leaveOutGrouped(withoutCommonRadical, partGroups) };

  const lessons = [...topicGroups, ...mergeSameNames([...radicalGroups, ...partGroups]), others].flatMap(({ name, topic, members }) => {
    const parts = divideEvenly(members, LARGEST_ADVANCED_LESSON);

    return parts.map((part, index) => ({
      name: parts.length > 1 ? `${name} ${index + 1}` : name,
      topic,
      members: part,
      position: part.reduce((total, member) => total + characters.indexOf(member), 0) / part.length,
    }));
  });

  return lessons.toSorted((first, second) => first.position - second.position).map(({ name, topic, members }, index) => {
    return { id: `lesson-${level}-${index + 1}`, level, name, topic, symbols: members.map(({ symbol }) => symbol).join('') };
  });
}

export function createLessons(level: KanjiLevel, characters: Character[]): Lesson[] {
  return CURATED_LESSONS[level] ? createCuratedLessons(level, characters) : createAdvancedLessons(level, characters);
}
