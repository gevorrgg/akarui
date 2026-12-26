/** Cards shows the entire chart; Lessons groups each base row with its variants. */
import type { ContentLibrary } from '../../content/ContentLibrary.ts';
import { getKanaFamilies, getKanaRows, type KanaFamily, type KanaScript } from '../../content/kanaRows.ts';
import type { KanaGroup } from '../../content/types.ts';
import type { Deck } from './decks.ts';

// These are picker identifiers, not kanji levels (0 through 5) or session.start level arguments.
const GROUPS = {
  basic: { level: 6, name: 'Basic' },
  voiced: { level: 7, name: 'Voiced' },
  combined: { level: 8, name: 'Combined' },
};

function capitalize(text: string): string {
  return text[0].toUpperCase() + text.slice(1);
}

/** Cards keep the original row name even if a filter removes the first sound. */
export function describeKanaRows(library: ContentLibrary, script: KanaScript, matchingSymbols: string[]) {
  const visible = new Set(matchingSymbols);

  return getKanaRows(script).flatMap(row => {
    const symbols = row.symbols.filter(symbol => visible.has(symbol));

    if (symbols.length === 0) {
      return [];
    }

    const name = capitalize(library.get(row.symbols[0]).romaji);

    return [{ name, groupName: GROUPS[row.group].name, symbols }];
  });
}

function makeLesson(library: ContentLibrary, { rows, symbols }: KanaFamily) {
  const { script, group } = rows[0];
  const sounds = symbols.map(symbol => library.get(symbol).romaji);
  const starts = rows.map(row => library.get(row.symbols[0]).romaji);
  const name = starts.map(capitalize).join(' + ');
  const levelName = `${capitalize(script)} · ${GROUPS[group].name}`;

  return {
    id: `kana-${script}-${sounds[0]}`,
    script,
    name,
    description: rows.map(row => row.symbols.join(' ')).join(' · '),
    symbols,
    isCustom: false,
    kanaGroup: group,
    kanaRowLengths: rows.map(row => row.symbols.length),
    levelName,
    searchText: [...rows.map(row => row.group), ...sounds].join(' '),
  };
}

/** Old links to a single voiced row open the family that now contains it. */
export function findKanaLesson(library: ContentLibrary, id: string) {
  const script = id.startsWith('kana-hiragana-') ? 'hiragana' : 'katakana';
  const family = getKanaFamilies(script).find(({ rows }) => rows.some(row => {
    return `kana-${script}-${library.get(row.symbols[0]).romaji}` === id;
  }));

  return family && makeLesson(library, family);
}

/** A lesson can include rows from both Basic and Voiced even when only one is enabled for regular study. */
function describeGroup(script: KanaScript, group: 'basic' | 'combined', enabled: KanaGroup[]): string {
  const scriptName = capitalize(script);
  const included: KanaGroup[] = group === 'basic' ? ['basic', 'voiced'] : ['combined'];
  const active = included.filter(candidate => enabled.includes(candidate));

  if (active.length === 0) {
    return `${scriptName} · Not in regular sessions. You can still start any lesson here.`;
  }

  return active.length === included.length ? scriptName : `${scriptName} · Only ${active[0]} rows in regular sessions.`;
}

/** Lessons and the offline card catalog use the same family IDs, names and sound boundaries. */
export function listKanaLessons(library: ContentLibrary, script: KanaScript) {
  return getKanaFamilies(script).map(family => makeLesson(library, family));
}

/** Every family can be opened explicitly, even outside the groups enabled for regular sessions. */
export function describeKanaLessons<Summary extends { learnedCount: number; count: number }>(
  library: ContentLibrary, script: KanaScript, enabled: KanaGroup[], search: string, custom: Deck[],
  present: (lesson: Deck) => Summary,
) {
  const lessons = listKanaLessons(library, script);

  if (search) {
    // Search whole sounds and their prefixes. "ka" should find the Ka row, not every row of Katakana.
    const terms = search.toLowerCase().split(/\s+/u).filter(term => !['+', 'row', 'rows'].includes(term));
    const matching = [...custom, ...lessons].filter(lesson => {
      const sounds = lesson.searchText.split(' ');
      const kana = lesson.symbols.join('');
      const ownText = lesson.isCustom ? `${lesson.name} ${lesson.description}`.toLowerCase() : '';

      return terms.every(term => ownText.includes(term) || kana.includes(term) || sounds.some(sound => sound.startsWith(term)));
    });

    return { isKana: true, results: matching.map(present) };
  }

  const levels = (['basic', 'combined'] as const).map(group => {
    const decks = lessons.filter(lesson => lesson.kanaGroup === group).map(present);

    return {
      ...GROUPS[group],
      description: describeGroup(script, group, enabled),
      learnedCount: decks.reduce((sum, deck) => sum + deck.learnedCount, 0),
      totalCount: decks.reduce((sum, deck) => sum + deck.count, 0),
      decks,
    };
  });

  return { isKana: true, levels, custom: custom.map(present) };
}
