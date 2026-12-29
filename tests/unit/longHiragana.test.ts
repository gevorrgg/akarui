import { describe, expect, test } from 'vitest';
import type { IpadicFeatures } from 'kuromoji';
import { estimateReadingMinutes } from '../../tools/reading/pipeline/difficulty.ts';
import { restoreSpacedKanaWords } from '../../tools/reading/pipeline/spacedKana.ts';
import { loadCollection } from '../../tools/reading/sources/collectionSource.ts';

describe('long beginner reading', () => {
  const originals = loadCollection('content-sources/reading/akarui-originals', '2026-12-28');

  test.each(['hiragana-013', 'hiragana-014', 'hiragana-015'])('%s is a full-length, translated hiragana story', id => {
    const stories = originals.texts.filter(text => text.uid === `akarui:${id}`);
    expect(stories).toHaveLength(1);
    const story = stories[0];
    const body = story.paragraphs.join('\n');
    expect(story.assignedLevel).toBe(6);
    expect(story.title).toMatch(/^[ぁ-ゖ ]+$/u);
    expect(body).toMatch(/^[ぁ-ゖ「」、。 \n]+$/u);
    // Even without punctuation or spaces these are long enough for fifteen real minutes.
    expect(estimateReadingMinutes(body.replace(/[^ぁ-ゖ]/gu, '').length, 6)).toBeGreaterThanOrEqual(15);
    expect(estimateReadingMinutes(body.length, 6)).toBeLessThanOrEqual(45);

    const sentences = story.paragraphs.filter(Boolean);
    expect(new Set(sentences).size).toBe(sentences.length);
    const translations = story.alignments!.filter(passage => passage.sentence);
    expect(translations.map(({ start, end }) => body.slice(start, end))).toEqual(
      sentences.map(sentence => sentence.replace(/[「」。]/gu, '')),
    );
    expect(translations.every(passage => /[a-z]/iu.test(passage.translation))).toBe(true);
    expect(story.alignments!.some(passage => !passage.sentence)).toBe(true);
  });

  test('a complete spaced noun is not mistaken for a verb with a classical auxiliary', () => {
    const token = (surface: string, lemma: string, part: string): IpadicFeatures => ({
      word_position: 1, word_type: 'KNOWN', surface_form: surface, basic_form: lemma, pos: part,
      pos_detail_1: '*', pos_detail_2: '*', pos_detail_3: '*', conjugated_type: '*', conjugated_form: '*',
    });
    const space = token(' ', '*', '記号');
    const inflection = [token('いき', 'いく', '動詞'), token('ます', 'ます', '助動詞')];
    const unknown = [token('いそが', 'いそぐ', '動詞'), token('ず', 'ぬ', '助動詞')];
    const restored = restoreSpacedKanaWords([
      token('ち', 'ちる', '動詞'), token('ず', 'ぬ', '助動詞'), space, ...inflection, space, ...unknown,
      space, token('たま', 'たま', '副詞'), token('ご', 'ご', '接頭詞'),
    ], {
      findEntry: word => word === 'ちず' || word === 'たまご'
        ? { readings: [word], glosses: [word === 'ちず' ? 'map' : 'egg'], partOfSpeech: 'n', rarity: 0, isCommon: true, isUsuallyKana: false }
        : undefined,
    });
    expect(restored[0]).toMatchObject({ surface_form: 'ちず', basic_form: 'ちず', pos: '名詞', reading: 'チズ' });
    expect(restored.slice(1, -1)).toEqual([space, ...inflection, space, ...unknown, space]);
    expect(restored.at(-1)).toMatchObject({ surface_form: 'たまご', pos: '名詞', reading: 'タマゴ' });
  });
});
