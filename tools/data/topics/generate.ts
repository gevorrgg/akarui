import type { ContentLibrary } from '../../../engine/content/ContentLibrary.ts';
import { INTRODUCTORY_TOPICS, topic, type TopicLesson } from '../../../engine/content/introductoryTopics.ts';
import { listSpellingSymbols } from '../../../engine/training/wordSymbols.ts';
import { classifyWords, type Candidate, type Rejections } from './classification.ts';
import { readThemes, type Family } from './semanticFields.ts';

type PublishedSection = ReturnType<typeof topic>;

const compareText = (first: string, second: string) => first < second ? -1 : first > second ? 1 : 0;

function byPriority(first: Candidate, second: Candidate): number {
  return first.priority - second.priority || compareText(first.text, second.text);
}

/**
 * Partition only one narrow semantic family at a time. Prefer a cut at a paragraph or
 * grammatical boundary over splitting a group of related terms for an exact lesson size.
 */
function groupNeighbours(members: Candidate[], excluded: Rejections) {
  const ordered = members.toSorted(byPriority);
  if (ordered.length === 9) excluded.set(ordered.pop()!.text, 'No coherent group of five');
  if (ordered.length < 5) {
    for (const { text } of ordered) excluded.set(text, 'No coherent group of five');
    return [];
  }
  ordered.sort((first, second) => compareText(first.cluster, second.cluster));
  const count = Math.max(Math.ceil(ordered.length / 8), Math.round(ordered.length / 6));
  const groups: Candidate[][] = [];
  for (let remaining = count; remaining > 1; remaining--) {
    const ideal = ordered.length / remaining;
    const cost = (size: number) => Math.abs(size - ideal)
      + (ordered[size - 1].cluster === ordered[size].cluster ? 1.5 : 0);
    const validSizes = [5, 6, 7, 8].filter(size => {
      const rest = ordered.length - size;
      return rest >= 5 * (remaining - 1) && rest <= 8 * (remaining - 1);
    });
    const size = validSizes.sort((first, second) => cost(first) - cost(second))[0];
    groups.push(ordered.splice(0, size).sort(byPriority));
  }
  groups.push(ordered.sort(byPriority));
  return groups.sort((first, second) => byPriority(first[0], second[0]));
}

/**
 * Reuse the checked-in publication as the membership registry. A later source refresh can
 * append lessons but cannot silently displace a word or change an in-progress lesson ID.
 */
function makeLessons(family: Family, members: Candidate[], previous: TopicLesson[], excluded: Rejections) {
  const prefix = 'set-' + family.key + '-';
  const published = previous.filter(([slug]) => slug.startsWith(prefix));
  const pending = new Map(members.map(candidate => [candidate.text, candidate]));
  for (const [slug, , texts] of published) {
    for (const text of texts.split(' ')) {
      if (!pending.delete(text)) throw new Error('Review changed membership in ' + slug + ': ' + text);
    }
  }
  const groups = groupNeighbours([...pending.values()], excluded);
  const lessons = [...published];
  for (const group of groups) {
    const lead = group[0].text;
    const slug = prefix + Array.from(lead, letter => letter.codePointAt(0)!.toString(36)).join('-');
    const name = groups.length + published.length === 1 ? family.title : family.title + ' · ' + lead;
    lessons.push([slug, name, group.map(candidate => candidate.text).join(' ')]);
  }
  return lessons;
}

/** Verify every actual path, including the pre-existing starter lessons, against the canonical dictionary. */
export function validateCatalogue(library: ContentLibrary, sections: PublishedSection[]) {
  const identifiers = new Set<string>();
  const spellings = new Set<string>();
  for (const section of sections) {
    const id = String(section.level);
    if (identifiers.has(id) || !section.lessons.length) throw new Error('Empty or duplicate topic: ' + section.name);
    identifiers.add(id);
    for (const lesson of section.lessons) {
      if (identifiers.has(lesson.id)) throw new Error('Duplicate topic lesson: ' + lesson.id);
      identifiers.add(lesson.id);
      if (lesson.texts.length < 5 || lesson.texts.length > 8) throw new Error('Invalid size: ' + lesson.id);
      for (const text of lesson.texts) {
        if (spellings.has(text)) throw new Error('Repeated dictionary reference: ' + text);
        if (!library.findWord(text)) throw new Error('Missing dictionary reference: ' + text);
        const symbols = listSpellingSymbols(library, text);
        if (!symbols.length || symbols.some(symbol => !library.has(symbol))) throw new Error('Unreachable: ' + text);
        spellings.add(text);
      }
    }
  }
  return spellings.size;
}

export type CatalogueRow = [level: number, pathTopic: string, name: string, lessons: TopicLesson[]];

export function generateCatalogue(library: ContentLibrary, previous: CatalogueRow[] = []) {
  const themes = readThemes();
  const excluded: Rejections = new Map();
  const candidates = classifyWords(library, themes, excluded);
  const catalogue: CatalogueRow[] = themes.map(({ level, pathTopic, name, families }) => {
    const earlier = previous.find(([identifier]) => identifier === level)?.[3] ?? [];
    const lessons = families.flatMap(family => makeLessons(family, candidates.get(family) ?? [], earlier, excluded));
    return [level, pathTopic, name, lessons];
  });
  const current = new Set(catalogue.flatMap(([, , , lessons]) => lessons.map(([slug]) => slug)));
  for (const [, , , lessons] of previous) {
    for (const [slug] of lessons) if (!current.has(slug)) throw new Error('Removed published lesson: ' + slug);
  }
  const sections = [...INTRODUCTORY_TOPICS, ...catalogue.map(row => topic(...row))];
  const unique = validateCatalogue(library, sections);
  if (unique + excluded.size !== library.getAllWords().length) throw new Error('Unaccounted dictionary entries');
  return { catalogue, sections, excluded, unique };
}
