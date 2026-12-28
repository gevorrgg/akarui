import type { ContentLibrary } from '../../../engine/content/ContentLibrary.ts';
import type { Word } from '../../../engine/content/types.ts';
import { INTRODUCTORY_TOPICS } from '../../../engine/content/introductoryTopics.ts';
import { listSpellingSymbols } from '../../../engine/training/wordSymbols.ts';
import { UNSUITABLE_TOPIC } from '../words.ts';
import { CURATED_FIELDS, EXCLUDED_SENSES } from './editorial.ts';
import { dictionaryKey, readClassifications, type Family, type Theme } from './semanticFields.ts';

export interface Candidate {
  text: string;
  /** WLSP grammatical class, subject and paragraph; unrelated homographs never get this far. */
  cluster: string;
  priority: number;
}

export type Rejections = Map<string, string>;

/** Resolve curated ambiguities by the ID of the actual word, not by tokens in a translation. */
function curatedFields(library: ContentLibrary, families: Map<string, Family>) {
  const selected = new Map<string, { key: string; order: number }>();
  for (const [key, words] of Object.entries(CURATED_FIELDS)) {
    if (!families.has(key)) throw new Error('Unknown editorial family: ' + key);
    for (const [order, text] of words.split(' ').entries()) {
      if (!library.findWord(text)) throw new Error('Missing editorial word: ' + text);
      if (selected.has(text)) throw new Error('Duplicate editorial word: ' + text);
      selected.set(text, { key, order });
    }
  }
  return selected;
}

/**
 * Prefer a common, easy-to-write entry within its semantic neighbourhood. The course already
 * ranks examples by JMdict frequency and everyday kana by corpus use. Neither is a word JLPT grade.
 */
function teachingPriority(library: ContentLibrary) {
  const kanaRanks = new Map(library.everydayWords.map(({ text }, ordinal) => [text, ordinal]));
  return (word: Word, symbols: string[]) => {
    let bestPosition = 20;
    let latestStage = 0;
    for (const symbol of symbols) {
      const character = library.get(symbol);
      const position = character.wordTexts.indexOf(word.text);
      if (position >= 0) bestPosition = Math.min(bestPosition, position);
      if (character.script === 'kanji') latestStage = Math.max(latestStage, 6 - character.level);
    }
    const kanaRank = kanaRanks.get(word.text);
    const frequencyCost = kanaRank === undefined ? bestPosition : Math.floor(kanaRank / 50);
    return latestStage * 10 + symbols.length * 2 + frequencyCost;
  };
}

/** Treat missing, conflicting and changed senses as review work, never as lesson filler. */
export function classifyWords(library: ContentLibrary, themes: Theme[], excluded: Rejections) {
  const originals = new Set(INTRODUCTORY_TOPICS.flatMap(theme => theme.lessons.flatMap(lesson => lesson.texts)));
  const families = new Map(themes.flatMap(theme => theme.families.flatMap(family =>
    family.fields.map(field => [field, family] as const))));
  const fields = readClassifications();
  const manual = curatedFields(library, families);
  const priority = teachingPriority(library);
  const candidates = new Map<Family, Candidate[]>();

  for (const word of library.getAllWords()) {
    const { text, reading, meanings } = word;
    if (originals.has(text)) continue;
    const classification = fields.get(text);
    const approved = manual.get(text);
    const matches = classification?.matches ?? [];
    const field = approved?.key ?? matches[0]?.slice(1, 5);
    const family = families.get(field);
    const symbols = listSpellingSymbols(library, text);
    if (EXCLUDED_SENSES.has(text) || UNSUITABLE_TOPIC.test(meanings.join(' '))) {
      excluded.set(text, 'Editorial or usage exclusion');
    } else if (classification && classification.sense !== dictionaryKey(reading, meanings[0])) {
      excluded.set(text, 'Changed dictionary sense');
    } else if (symbols.length === 0 || !symbols.every(symbol => library.has(symbol))) {
      excluded.set(text, 'Unresolved spelling');
    } else if (!approved && matches.length === 0) {
      excluded.set(text, 'No exact spelling and reading match');
    } else if (!approved && matches.length > 1) {
      excluded.set(text, 'Multiple semantic fields');
    } else if (!family) {
      excluded.set(text, 'Outside selected fields');
    } else {
      // The dictionary identifies a number of verbal nouns as verbs (e.g. 研究).
      // Preserve the semantic match and use both classifications to order neighbours.
      const cluster = approved?.key ?? matches[0].slice(0, 7) + '-' + word.wordClass;
      const members = candidates.get(family) ?? [];
      members.push({ text, cluster, priority: approved?.order ?? priority(word, symbols) });
      candidates.set(family, members);
    }
  }
  return candidates;
}
