/** Generate the widget's offline answer table once, not whenever the learner's progress changes. */
import { getMainPronunciation, type ContentLibrary } from '../../engine/content/ContentLibrary.ts';
import type { KanjiLevel } from '../../engine/content/types.ts';
import type { WidgetCatalog, WidgetSource } from '../../engine/content/widgetCards.ts';
import { withoutOkuriganaDot } from '../../engine/core/kana.ts';
import { listKanaLessons } from '../../engine/interface/commands/kanaLessons.ts';
import { capitalize } from '../../engine/interface/wording.ts';

const KANA_SCRIPTS = ['hiragana', 'katakana'] as const;

/** Common dictionary order is authoritative. When there is no common reading of
 * a kind, retain just one attested alternative. A dotted kun stem keeps its ending.
 */
export function widgetReadings(common: string[], rare: string[]): string[] {
  const candidates = common.length ? common : rare.slice(0, 1);
  return [...new Set(candidates.map(withoutOkuriganaDot).filter(Boolean))].slice(0, 3);
}

/** The speech helper falls back to the literal kanji; that isn't a reading to show on a card. */
function answerFor(library: ContentLibrary, symbol: string) {
  const character = library.get(symbol);

  if (character.script !== 'kanji') {
    return { reading: character.romaji, meaning: '' };
  }

  const pronunciation = getMainPronunciation(library, character);
  const reading = pronunciation === symbol
    ? withoutOkuriganaDot(character.rareKunReadings[0] ?? character.rareOnReadings[0] ?? '')
    : pronunciation;

  const on = widgetReadings(character.onReadings, character.rareOnReadings);
  const kun = widgetReadings(character.kunReadings, character.rareKunReadings);
  return { reading, meaning: character.meanings[0] ?? '', ...(on.length && { on }), ...(kun.length && { kun }) };
}

/** The full scripts and levels partition the catalog. Family lessons only reference those answers. */
export function createWidgetCatalog(library: ContentLibrary, levels: { level: KanjiLevel; name: string }[]): WidgetCatalog {
  const sources: WidgetSource[] = KANA_SCRIPTS.map(script => ({
    id: script, name: capitalize(script), symbols: library.getKana(script).map(character => character.symbol),
  }));

  for (const { level, name } of levels) {
    sources.push({ id: `jlpt:${level}`, name, symbols: library.getSymbolsOfLevel(level) });
  }

  const cards: WidgetCatalog['cards'] = {};
  for (const source of sources) {
    for (const symbol of source.symbols) cards[symbol] = answerFor(library, symbol);
  }

  for (const script of KANA_SCRIPTS) {
    for (const { id, name, symbols } of listKanaLessons(library, script)) {
      sources.push({ id, name: `${capitalize(script)} · ${name}`, symbols });
    }
  }

  return { version: 1, sources, cards };
}
