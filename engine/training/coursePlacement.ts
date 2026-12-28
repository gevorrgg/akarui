/** A frozen cohort belongs with its last spelling prerequisite, not the most recently visited shelf. */
import { ALL_LEVELS, type ContentLibrary } from '../content/ContentLibrary.ts';
import { getKanaFamilies } from '../content/kanaRows.ts';
import type { WordLesson } from '../core/wordCourse.ts';
import { isKanji } from '../core/kana.ts';
import { listSpellingSymbols } from './wordSymbols.ts';

const positions = new WeakMap<ContentLibrary, Map<string, number>>();

/** The index is in lesson order, including the base and derived rows of each kana family.
 * No level dictionaries are needed. Old cohorts without an anchor use the same deterministic lookup.
 */
export function placementAfter(library: ContentLibrary, texts: string[]): string | undefined {
  let order = positions.get(library);
  if (!order) {
    const signs = [
      ...getKanaFamilies('hiragana').flatMap(family => family.symbols),
      ...getKanaFamilies('katakana').flatMap(family => family.symbols),
      ...ALL_LEVELS.flatMap(level => library.getSymbolsOfLevel(level)),
    ];
    order = new Map(signs.map((sign, index) => [sign, index]));
    positions.set(library, order);
  }

  let last = -1;
  let anchor: string | undefined;
  for (const text of texts) {
    for (const sign of listSpellingSymbols(library, text)) {
      const position = order.get(sign);
      if (position !== undefined && position > last) {
        last = position;
        anchor = sign;
      }
    }
  }
  return anchor;
}

/** Only name a shared feature if it holds for the whole lesson. Otherwise use actual dictionary keys. */
export function courseTitle({ texts }: WordLesson): string {
  if (texts.every(text => /^[あいうえお]+$/u.test(text))) return 'First words';
  if (texts.length === 1) return texts[0];
  const common = [...texts[0]].find(sign => isKanji(sign) && texts.every(text => text.includes(sign)));
  if (common) return 'Words with ' + common;
  if (texts.every(text => /^[一-鿿々]{2,}$/u.test(text))) return 'Compounds · ' + texts[0];
  if (texts.every(text => /^[一-鿿].*[ぁ-ゖ]$/u.test(text))) return 'Kana endings · ' + texts[0];
  return texts.slice(0, 2).join(' ・ ');
}
