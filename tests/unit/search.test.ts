/** Searching Cards and Lessons by meaning finds every form of a word: "hesitation" finds "hesitate". */
import { beforeAll, describe, expect, test } from 'vitest';
import type { ContentLibrary } from '../../engine/content/ContentLibrary.ts';
import { findEnglishStem } from '../../engine/core/englishStem.ts';
import { searchCharacters } from '../../engine/training/progress.ts';
import { HarnessApp } from '../../tools/engineHarness.ts';
import { SCENARIO_START } from '../../tools/studyScenario.ts';
import { loadLibrary } from './helpers.ts';

let library: ContentLibrary;

beforeAll(async () => {
  library = await loadLibrary();
});

test('indexed Cards lookup matches a full scan without loading study levels', () => {
  const app = new HarnessApp(SCENARIO_START);
  app.open();
  for (const search of ['water', 'Hesitating ', 'hesitation', 'kyo', 'きゃ', 'ツ', '山水', 'constructor', 'たべる', 'お']) {
    const page = app.call('browse', { search });
    const symbols = page.tiles.map((tile: { symbol: string }) => tile.symbol);
    expect(symbols.sort(), search).toEqual(searchCharacters(library, search).sort());
  }
});

describe('English stems', () => {
  test('follow the examples of the Porter algorithm', () => {
    const examples: Record<string, string> = {
      caresses: 'caress', ponies: 'poni', cats: 'cat', agreed: 'agre', plastered: 'plaster', motoring: 'motor',
      sing: 'sing', hopping: 'hop', falling: 'fall', filing: 'file', happy: 'happi', sky: 'sky',
      relational: 'relat', conditional: 'condit', rational: 'ration', generalization: 'gener', adoption: 'adopt',
      controlling: 'control', roll: 'roll',
    };

    for (const [word, stem] of Object.entries(examples)) {
      expect(findEnglishStem(word), word).toBe(stem);
    }
  });

  test('join the forms of one word, and keep short or foreign words as they are', () => {
    const forms = ['hesitation', 'hesitate', 'hesitating', 'hesitant', 'hesitated'];

    expect(new Set(forms.map(findEnglishStem))).toEqual(new Set(['hesit']));
    expect(findEnglishStem('go')).toBe('go');
    expect(findEnglishStem('make up')).toBe('make up');
  });
});

describe('searching by meaning', () => {
  test('in Cards finds a kanji by another form of a word of its meaning', () => {
    expect(searchCharacters(library, 'hesitation')).toEqual(expect.arrayContaining(['躊', '躇']));
    expect(searchCharacters(library, 'Hesitating ')).toEqual(expect.arrayContaining(['躊', '躇']));
    expect(searchCharacters(library, 'hesitation')).toEqual(searchCharacters(library, 'hesitate'));
  });

  test('in Cards still needs a whole word, so a short search does not find everything', () => {
    expect(searchCharacters(library, 'hes')).not.toContain('躊');
  });

  test('in Lessons finds the lessons with such a kanji, and still finds a word while it is being typed', () => {
    const app = new HarnessApp(SCENARIO_START);
    app.open(true);
    const matchesOf = (search: string) => app.call('decks', { script: 'kanji', search }).results.map(({ matches }: { matches: string }) => matches).join('');

    expect(matchesOf('hesitation')).toContain('躊');
    expect(matchesOf('hesit')).toContain('躊');
  });
});
