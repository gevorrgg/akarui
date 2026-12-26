import { beforeAll, describe, expect, test } from 'vitest';
import type { ContentLibrary } from '../../engine/content/ContentLibrary.ts';
import { chooseDrawingMode } from '../../engine/questions/drawingJudge.ts';
import { createIntroductionDrawing } from '../../engine/training/introductionDrawing.ts';
import { createLearner, loadLibrary } from './helpers.ts';

let library: ContentLibrary;

beforeAll(async () => {
  library = await loadLibrary([5]);
});

describe('writing a new character', () => {
  test.each([
    ['水', 'water'], ['あ', 'a'], ['ヂ', 'ji'], ['きゃ', 'kya'], ['キョ', 'kyo'],
  ])('traces all of %s, then asks for it from memory without showing the model', (symbol, cue) => {
    const options = { library, learner: createLearner() };
    const character = library.get(symbol);
    const guided = createIntroductionDrawing(options, character, 'guided');
    const independent = createIntroductionDrawing(options, character, 'independent');

    if (guided?.question.kind !== 'drawing' || independent?.question.kind !== 'drawing') {
      throw new Error(`Expected both writing steps for ${symbol}.`);
    }

    expect(guided.exercise.id).toBe('trace');
    expect(guided.question).toMatchObject({ symbol, skill: 'writing', guidance: 'trace' });
    expect(chooseDrawingMode(guided.question, 'when-finished')).toBe('each-stroke');
    expect(independent.exercise.id).toBe('write-meaning');
    expect(independent.question).toMatchObject({ symbol, skill: 'writing', guidance: 'none', prompt: { kind: 'text', text: cue } });
    expect(independent.question.studyMilliseconds).toBeUndefined();
    expect(independent.question.strokesToDraw).toBeUndefined();
    expect(guided.question.strokesToDraw).toBeUndefined();
    expect(JSON.stringify(independent.question.prompt)).not.toContain(symbol);
    expect(independent.question.speech).toBe(guided.question.speech);
    expect(options.learner.introducedSymbols).toEqual([]);
  });

  test('uses the readings chosen for the card', () => {
    const learner = createLearner();
    learner.preferReadings('日', { on: 'ジツ' });
    const drawing = createIntroductionDrawing({ library, learner }, library.get('日'), 'independent');
    expect(drawing?.question).toMatchObject({ prompt: { kind: 'text', text: 'day, sun', note: 'ジツ · ひ' } });
  });

  test('does not open an empty writing pad if the symbol has no model', () => {
    const options = { library, learner: createLearner() };
    const withoutModel = { ...library.get('水'), symbol: 'missing' };
    expect(createIntroductionDrawing(options, withoutModel, 'guided')).toBeNull();
    expect(createIntroductionDrawing(options, withoutModel, 'independent')).toBeNull();
  });
});
