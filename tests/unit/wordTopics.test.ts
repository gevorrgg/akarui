import { readFileSync } from 'node:fs';
import { beforeAll, describe, expect, test } from 'vitest';
import type { ContentLibrary } from '../../engine/content/ContentLibrary.ts';
import { INTRODUCTORY_TOPICS } from '../../engine/content/introductoryTopics.ts';
import { TOPIC_CATALOGUE, TOPIC_PREVIEWS } from '../../engine/content/topicCatalogue.generated.ts';
import { TOPIC_SECTIONS, WORD_TOPICS } from '../../engine/content/wordTopics.ts';
import { DECK_TOPICS } from '../../engine/content/deckTopics.ts';
import { loadCourseForTopics, renderCatalogue } from '../../tools/data/topics/build.ts';
import { generateCatalogue, validateCatalogue } from '../../tools/data/topics/generate.ts';

describe('offline vocabulary catalogue', () => {
  let course: ContentLibrary;
  beforeAll(async () => { course = await loadCourseForTopics(); });

  test('validates every topic, path key, lesson, word and prerequisite, including legacy references', () => {
    const pathTopics = new Set(['numbers', ...DECK_TOPICS.map(topic => topic.id)]);
    expect(TOPIC_SECTIONS.every(section => pathTopics.has(section.pathTopic))).toBe(true);
    expect(TOPIC_SECTIONS.length).toBeGreaterThanOrEqual(100);
    expect(WORD_TOPICS.length).toBeGreaterThanOrEqual(1000);
    expect(validateCatalogue(course, TOPIC_SECTIONS)).toBeGreaterThanOrEqual(6000);
    expect(validateCatalogue(course, INTRODUCTORY_TOPICS)).toBe(268);
    expect(WORD_TOPICS.find(lesson => lesson.id === 'topic-words-counting')?.texts)
      .toEqual(['一つ', '二つ', '三つ', '四つ', '五つ']);
    expect(() => validateCatalogue(course, [TOPIC_SECTIONS[0], TOPIC_SECTIONS[0]])).toThrow('duplicate topic');
  });

  test('a clean generation and an incremental refresh reproduce the shipped catalogue byte for byte', () => {
    const original = readFileSync('engine/content/topicCatalogue.generated.ts', 'utf8');
    const first = generateCatalogue(course);
    expect(renderCatalogue(first, course)).toBe(original);
    expect(renderCatalogue(generateCatalogue(course, TOPIC_CATALOGUE), course)).toBe(original);
    expect(first.excluded.size + first.unique).toEqual(course.getAllWords().length);
    expect(first.excluded.get('ある')).toBe('Multiple semantic fields');
    expect(first.excluded.get('ぶり')).toBe('Editorial or usage exclusion');
  });

  test('all row captions lead with the meaning of one whole dictionary spelling from that lesson', () => {
    expect(Object.keys(TOPIC_PREVIEWS)).toHaveLength(WORD_TOPICS.length);
    for (const lesson of WORD_TOPICS) {
      const { preview, description } = TOPIC_PREVIEWS[lesson.id];
      expect(lesson.texts).toContain(preview);
      expect(description.startsWith(course.getWord(preview).meanings[0])).toBe(true);
      expect([...preview].length).toBeLessThanOrEqual(4);
    }
  });

  test('uses actual dictionary senses rather than loose gloss matches', () => {
    const topicOf = (text: string) =>
      TOPIC_SECTIONS.find(section => section.lessons.some(lesson => lesson.texts.includes(text)))?.name;
    expect(topicOf('便')).toBe('Airports');
    expect(topicOf('りんご')).toBe('Fruits');
    expect(topicOf('食べる')).toBe('Food & Drinks');
    expect(topicOf('美しい')).toBe('Adjectives');
    expect(topicOf('ドリル')).toBeUndefined(); // The selected sense is a drill bit, not a classroom exercise.
    expect(topicOf('さる')).toBeUndefined(); // The selected sense is an ape, not a demonstrative.
    expect(topicOf('ところ')).toBe('Finding your way'); // "Place", not the plant with the same reading.
    expect(topicOf('君が代')).toBeUndefined(); // This entry describes a reign, not the anthem.
    expect(topicOf('土俵')).toBe('Leisure and sport');
    expect(topicOf('洗濯物')).toBe('Clothes and fabrics');
    expect(topicOf('肥料')).toBe('Farming and industry');
    expect(topicOf('カンニング')).toBe('School life');
    expect(topicOf('宝物')).toBe('Art and literature');
  });

  test('rejects broken references or a disappearing published lesson instead of silently renumbering it', () => {
    const previous = structuredClone(TOPIC_CATALOGUE);
    previous[0][3][0][2] += ' absent-reference';
    expect(() => generateCatalogue(course, previous)).toThrow('Review changed membership');
    previous[0][3][0][0] = 'removed-family';
    expect(() => generateCatalogue(course, previous)).toThrow('Removed published lesson');
  });
});
