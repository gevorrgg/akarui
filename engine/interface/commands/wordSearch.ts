/** Search across the course and the offline dictionary without changing either collection. */
import { ALL_LEVELS, type ContentLibrary } from '../../content/ContentLibrary.ts';
import type { DictionaryRow } from '../../content/types.ts';
import { normalizeReading, toHiragana, toRomaji } from '../../core/kana.ts';
import type { Learner } from '../../core/Learner.ts';
import type { EngineContext } from '../EngineContext.ts';

type SearchRow = [text: string, reading: string, meaning: string, terms: string];
const catalogues = new WeakMap<EngineContext, WordCatalogue>();

function searchRow([text, reading, romaji, meanings, , , otherReadings]: DictionaryRow): SearchRow {
  const alternatives = otherReadings?.flatMap(sound => [toHiragana(sound), toRomaji(sound)]) ?? [];
  const terms = [text, toHiragana(reading), romaji, ...alternatives, ...meanings].join(' ').toLowerCase();
  return [text, reading, meanings[0], terms];
}

/** Course order stays stable. A deliberate lookup searches both collections; without
 * a query, only a learner's own additions join the ordinary shelf and exam scope.
 */
class WordCatalogue {
  private readonly course: Map<string, SearchRow>;
  private readonly library: ContentLibrary;
  private supplement?: SearchRow[];

  constructor(context: EngineContext) {
    this.library = context.library;
    const file = this.library.wordSearchFile;
    if (!file) context.ensureLevelsLoaded(ALL_LEVELS);
    const rows: SearchRow[] = file ? context.readContentFile<SearchRow[]>(file) : this.library.getAllWords().map(word =>
      [word.text, word.reading, word.meanings[0], [word.text, normalizeReading(word.reading), toRomaji(word.reading),
        ...word.meanings].join(' ').toLowerCase()]);
    this.course = new Map(rows.map(row => [row[0], row]));
  }

  has(text: string) {
    return this.course.has(text) || this.library.dictionary.has(text);
  }

  get(text: string) {
    const courseWord = this.course.get(text);
    if (courseWord) return courseWord;
    const entry = this.library.dictionary.get(text);
    return entry && searchRow(entry);
  }

  rows(learner: Learner, searching: boolean): Iterable<SearchRow>[] {
    if (searching) {
      this.supplement ??= Array.from(this.library.dictionary.values(), searchRow);
      return [this.course.values(), this.supplement];
    }
    const personal = new Set([...learner.shownWordTexts, ...learner.difficultWordTexts]);
    for (const id of learner.savedIds) if (id.startsWith('word:')) personal.add(id.slice(5));
    for (const deck of learner.decks) {
      for (const id of deck.wordIds ?? []) personal.add(id.slice(5));
    }
    const additions: SearchRow[] = [];
    for (const text of personal) {
      if (this.course.has(text)) continue;
      const row = this.get(text);
      if (row) additions.push(row);
    }
    return [this.course.values(), additions];
  }
}

export function wordCatalogue(context: EngineContext) {
  let catalogue = catalogues.get(context);
  if (!catalogue) {
    catalogue = new WordCatalogue(context);
    catalogues.set(context, catalogue);
  }
  return catalogue;
}

/** Long vowels may be written with a macron, doubled vowels or a kana spelling.
 * These search aliases do not relax the rules for grading typed answers.
 */
function searchForms(literal: string) {
  const expanded = literal.replaceAll('ā', 'aa').replaceAll('ī', 'ii').replaceAll('ū', 'uu').replaceAll('ē', 'ee');
  const variants = [expanded.replaceAll('ō', 'ou'), expanded.replaceAll('ō', 'oo')];
  return [...new Set([literal, ...variants, ...variants.map(normalizeReading)])].filter(Boolean);
}

/** Exact spelling, full reading or meaning, then prefixes and substrings. Maintain
 * the catalogue's order within a rank so pagination is repeatable across devices.
 */
export function wordMatchRank(search: string) {
  const literal = search.trim().normalize('NFKC').toLowerCase();
  const forms = searchForms(literal);
  return ([text, reading, meaning, terms]: SearchRow): number => {
    if (text === literal) return 0;
    if (!forms.some(form => terms.includes(form))) return -1;
    const kana = toHiragana(reading);
    if (forms.includes(kana) || meaning.toLowerCase() === literal) return 1;
    if (forms.some(form => /^[ぁ-ゖー]+$/.test(form) && terms.includes(' ' + form + ' '))) return 1;
    if (text.startsWith(literal) || forms.some(form => kana.startsWith(form))) return 2;
    return 3;
  };
}
