/**
 * Divides the kanji of a level into lessons: small groups with something in common, each kanji in exactly
 * one. N5 and N4 were put together by hand. The harder levels are grouped by the topics of
 * engine/content/deckTopics.ts, and what fits no topic is gathered in "More Kanji".
 */
import { DECK_TOPICS, type DeckTopic } from '../../engine/content/deckTopics.ts';
import type { Character, KanjiLevel, Lesson } from '../../engine/content/types.ts';
import { CURATED_LESSONS } from './curatedLessons.ts';

const LARGEST_LESSON = 6;
const SMALLEST_LESSON = 3;
/** N1 and beyond hold thousands of kanji for advanced learners. Larger lessons keep their lists readable. */
const LARGEST_ADVANCED_LESSON = 12;
const EASIEST_ADVANCED_LEVEL = 1;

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

function createCuratedLessons(level: KanjiLevel, characters: Character[]): Lesson[] {
  const lessons = CURATED_LESSONS[level]!;
  const inLessons = lessons.flatMap(({ symbols }) => [...symbols]);
  const inLevel = characters.map(({ symbol }) => symbol);
  const isComplete = inLessons.toSorted().join('') === inLevel.toSorted().join('');

  if (!isComplete) {
    const missing = inLevel.filter(symbol => !inLessons.includes(symbol)).join('');
    throw new Error(`Each kanji of level ${level} must be in exactly one curated lesson. Missing: ${missing || 'none, so one is listed twice or belongs to another level'}.`);
  }

  return lessons.map(({ name, symbols }, index) => ({ id: `lesson-${level}-${index + 1}`, level, name, symbols, topic: null }));
}

/** @param characters In the order they are best learned in, so that lessons with the earliest kanji come first. */
function createTopicLessons(level: KanjiLevel, characters: Character[]): Lesson[] {
  const largestSize = level <= EASIEST_ADVANCED_LEVEL ? LARGEST_ADVANCED_LESSON : LARGEST_LESSON;
  const byTopic = Map.groupBy(characters, findTopic);
  const groups = [...byTopic].filter(([topic, members]) => topic !== undefined && members.length >= SMALLEST_LESSON);
  const inGroups = new Set(groups.flatMap(([, members]) => members));
  const others = characters.filter(character => !inGroups.has(character));

  const lessons = [...groups, [undefined, others] as const].flatMap(([topic, members]) => {
    const parts = divideEvenly(members, largestSize);

    return parts.map((part, index) => ({
      name: `${topic?.name ?? 'More Kanji'}${parts.length > 1 ? ` ${index + 1}` : ''}`,
      topic: topic?.id ?? null,
      members: part,
      position: part.reduce((total, member) => total + characters.indexOf(member), 0) / part.length,
    }));
  });

  return lessons.toSorted((first, second) => first.position - second.position).map(({ name, topic, members }, index) => {
    return { id: `lesson-${level}-${index + 1}`, level, name, topic, symbols: members.map(({ symbol }) => symbol).join('') };
  });
}

export function createLessons(level: KanjiLevel, characters: Character[]): Lesson[] {
  return CURATED_LESSONS[level] ? createCuratedLessons(level, characters) : createTopicLessons(level, characters);
}
