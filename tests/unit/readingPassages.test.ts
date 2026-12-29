import { describe, expect, test } from 'vitest';
import { toRomaji } from '../../engine/core/kana.ts';
import { readCount, countStartingAt } from '../../tools/reading/pipeline/counters.ts';
import { loadCollection } from '../../tools/reading/sources/collectionSource.ts';
import { alignTranslation } from '../../tools/reading/sources/translationSource.ts';
import { projectBody } from '../../tools/reading/pipeline/hiragana.ts';
import { practiceLevel } from '../../tools/reading/pipeline/difficulty.ts';
import { TextAnalyzer } from '../../tools/reading/pipeline/analyzer.ts';
import type { Jmdict } from '../../tools/reading/pipeline/jmdict.ts';

const originals = loadCollection('content-sources/reading/akarui-originals', 'test').texts;
const shopping = originals.find(text => text.uid === 'akarui:hiragana-011')!;

describe('Offline reader forms and alignments', () => {
  test('two requests, the same lemma, one indivisible price and exact sentence spans', async () => {
    // Run the actual tokenizer offline, even on a clean build without a cached JMdict archive.
    const lexicon = { findEntry: () => undefined, readingsOf: () => new Set(), lookUp: () => [] } as unknown as Jmdict;
    const analyzer = await TextAnalyzer.create(lexicon);
    const analysis = analyzer.analyze(shopping);
    expect(analysis.statistics.characters).toBe(113);
    const requests = analysis.tokens.filter(token => token.vocabulary?.lemma === 'くださる');
    expect(requests).toHaveLength(2);
    for (const request of requests) {
      expect(request.pronunciation).toBe('ください');
      expect(toRomaji(request.pronunciation!)).toBe('kudasai');
      expect(request.meaning).toBe('please give me …');
      expect(request.vocabulary?.reading).toBe('くださる');
      expect(shopping.alignments?.find(entry => entry.start === request.start && entry.end === request.start + request.length)?.translation).toBe(request.meaning);
    }
    expect(analysis.tokens.find(token => token.start === analysis.body.indexOf('で さんびゃく'))?.meaning).toContain('total');
    const price = analysis.body.indexOf('さんびゃくえん');
    for (let offset = price; offset < price + 'さんびゃくえん'.length; offset++) {
      const piece = analysis.tokens.find(token => token.start <= offset && offset < token.start + token.length);
      expect(piece).toMatchObject({ start: price, length: 'さんびゃくえん'.length, romaji: 'sanbyaku en', meaning: '300 yen' });
    }
    const forms = analyzer.analyze({ ...shopping, paragraphs: ['三百円と300円。三本、六匹。ここで まって ください。ぜんぶでさんびゃくえんです。'] });
    expect(forms.tokens.filter(token => token.meaning === '300 yen')).toHaveLength(3);
    expect(forms.tokens.some(token => token.meaning === 'please … (request)')).toBe(true);
  });

  test('inline hiragana uses whole words and source spans, preserving the original offsets', async () => {
    const readings = new Map([['学校', 'がっこう'], ['食べる', 'たべる']]);
    const lexicon = {
      findEntry: () => undefined, lookUp: () => [],
      readingsOf: (lemma: string) => new Set(readings.has(lemma) ? [readings.get(lemma)] : []),
    } as unknown as Jmdict;
    const analyzer = await TextAnalyzer.create(lexicon);
    const sentence = '学校で食べる。三百円と300円、コーヒー。';
    const analysis = analyzer.analyze({ ...shopping, paragraphs: [sentence], alignments: [] });
    const edition = projectBody(analysis);
    expect(edition?.text).toBe('がっこうでたべる。さんびゃくえんとさんびゃくえん、こーひー。');
    expect(edition?.projection[sentence.indexOf('食')]).toEqual({ text: 'たべる', romaji: 'taberu' });
    expect(edition?.projection[sentence.indexOf('300')]).toEqual({ text: 'さんびゃくえん', romaji: 'sanbyaku en' });
    expect(analysis.body).toBe(sentence);
    const annotated = analyzer.analyze({
      ...shopping, paragraphs: ['一昨日の朝。'], alignments: [],
      sourceRuby: [{ start: 0, length: 5, reading: 'おとといのあさ' }],
    });
    expect(projectBody(annotated)?.text).toBe('おとといのあさ。');
    expect(projectBody(analyzer.analyze({ ...shopping, paragraphs: ['難解。'], alignments: [] }))).toBeUndefined();
  });

  test('removing the spelling burden cannot turn advanced prose into beginner practice', () => {
    const features = { 'part.rareWords': 2, 'part.sentenceLength': 4, 'part.literaryGrammar': 0, 'part.otherGrammar': 1 };
    const source = { level: 4, score: 29, kanjiNeeded: 3, features } as const;
    expect(practiceLevel(source)).toBe(6);
    expect(practiceLevel({ ...source, level: 0 })).toBe(2);
    expect(practiceLevel({ ...source, features: { ...features, 'part.literaryGrammar': 12 } })).toBe(5);
  });

  test('sound changes and fullwidth digits, not a suffix of a larger number or Japan', () => {
    for (const [surface, pronunciation] of Object.entries({
      '３００円': 'さんびゃくえん', '六百円': 'ろっぴゃくえん', '八千円': 'はっせんえん', '3本': 'さんぼん',
      '一本': 'いっぽん', '四本': 'よんほん', '六匹': 'ろっぴき', '三人': 'さんにん', '二人': 'ふたり',
      '四人': 'よにん', '八個': 'はっこ', '10冊': 'じゅっさつ', '一分': 'いっぷん', 'みっつ': 'みっつ',
    })) expect(readCount(surface)?.pronunciation, surface).toBe(pronunciation);
    expect(countStartingAt('十分ぐらいでつきました', 0, 'じゅうぶん')?.pronunciation).toBe('じゅっぷん');
    expect(countStartingAt('歩いて十分です', 3, 'じゅうぶん')?.meaning).toBe('10 minutes');
    expect(countStartingAt('十分有益', 0, 'じゅうぶん')).toBeUndefined();
    expect(countStartingAt('おなか が いっぱい です', 6)).toBeUndefined();
    expect(countStartingAt('みず を いっぱい ください', 5)?.meaning).toBe('1 cupful');
    expect(countStartingAt('おへや は ごかい の', 6)?.meaning).toBe('floor 5');
    expect(readCount('にほん')).toBeUndefined();
    expect(countStartingAt('二万三百円', 2)).toBeUndefined();
    expect(countStartingAt('さんびゃくえんぴつ', 0)).toBeUndefined();
  });

  test('translation is by ordered occurrence, never by a partial dictionary match', () => {
    const body = '「はい。」\n「はい。」';
    const result = alignTranslation(body, [['「はい。」', 'Yes.'], ['「はい。」', 'Here you go.']]);
    expect(result.alignments?.map(entry => [entry.start, entry.end, entry.translation])).toEqual([[1, 3, 'Yes.'], [7, 9, 'Here you go.']]);
    expect(() => alignTranslation(body, [['「はい。」', 'Yes.']])).toThrow();
    expect(() => alignTranslation('みず。', [['みず。', 'Water.', [['おちゃ', 'Tea']]]])).toThrow();
    expect(shopping.alignments?.find(entry => !entry.sentence && shopping.paragraphs.join('\n').slice(entry.start, entry.end) === 'ぎゅうにゅう も')?.translation).toBe('some milk too');
  });
});
