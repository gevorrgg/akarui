import type { IpadicFeatures } from 'kuromoji';
import { toKatakana } from '../../../engine/core/kana.ts';
import type { Jmdict } from './jmdict.ts';

/** Classical auxiliaries that survive in older modern prose and in verse. */
export const LITERARY_FORMS = new Set(['ぬ', 'ず', 'べし', 'ごとし', 'まじ', 'たり', 'り', 'き', 'けり', 'む', 'じ', 'なり', 'めり', 'らむ', 'けむ', 'つ', 'まい']);
const NON_INFLECTING_PARTS = new Set(['名詞', '副詞', '接頭詞', '連体詞', '感動詞']);

/**
 * In original kana readers the author separates words with spaces. IPADIC sometimes reads
 * ちず as ち + classical ず, or えき as え + classical き. That breaks both word selection
 * and the grammar estimate. It also splits nouns like たまご into the adverb たま and
 * the prefix ご. Require a common JMdict headword covering the entire space/punctuation-
 * delimited word; never collapse ordinary inflections or attached particles.
 */
export function restoreSpacedKanaWords(tokens: IpadicFeatures[], dictionary: Pick<Jmdict, 'findEntry'>): IpadicFeatures[] {
  const restored: IpadicFeatures[] = [];

  for (let start = 0; start < tokens.length;) {
    if (tokens[start].pos === '記号') {
      restored.push(tokens[start++]);
      continue;
    }

    let end = start + 1;
    while (end < tokens.length && tokens[end].pos !== '記号') {
      end += 1;
    }

    const parts = tokens.slice(start, end);
    start = end;
    const classical = parts.some(part => part.pos === '助動詞' && LITERARY_FORMS.has(part.basic_form));
    const fragmented = parts.length > 1 && parts.every(part => NON_INFLECTING_PARTS.has(part.pos));
    if (!classical && !fragmented) {
      restored.push(...parts);
      continue;
    }

    const word = parts.map(part => part.surface_form).join('');
    const entry = /^[ぁ-ゖ]+$/u.test(word) ? dictionary.findEntry(word, word) : undefined;
    const allowed = classical ? ['n', 'num', 'adj-na', 'pn'] : ['n'];
    if (!entry?.isCommon || !allowed.includes(entry.partOfSpeech)) {
      restored.push(...parts);
      continue;
    }

    const reading = toKatakana(word);
    const nounType = entry.partOfSpeech === 'pn' ? '代名詞' : entry.partOfSpeech === 'adj-na' ? '形容動詞語幹' : '一般';
    restored.push({
      word_position: parts[0].word_position, word_type: 'KNOWN', surface_form: word, basic_form: word,
      pos: '名詞', pos_detail_1: nounType,
      pos_detail_2: '*', pos_detail_3: '*', conjugated_type: '*', conjugated_form: '*',
      reading, pronunciation: reading,
    });
  }

  return restored;
}
