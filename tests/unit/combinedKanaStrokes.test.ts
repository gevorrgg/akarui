import { beforeAll, describe, expect, it } from 'vitest';
import type { ContentLibrary } from '../../engine/content/ContentLibrary.ts';
import { presentCard, presentStrokes } from '../../engine/interface/presentation.ts';
import { DrawingJudge, getTolerance } from '../../engine/questions/drawingJudge.ts';
import { createLearner, loadLibrary } from './helpers.ts';

let library: ContentLibrary;

beforeAll(async () => {
  library = await loadLibrary([]);
});

describe.each(['hiragana', 'katakana'] as const)('writing %s', script => {
  it('supplies a full native model for every sound, including each combined pair', () => {
    const kana = library.getKana(script);
    const learner = createLearner();
    const fullSize: Record<string, string> = { ゃ: 'や', ゅ: 'ゆ', ょ: 'よ', ャ: 'ヤ', ュ: 'ユ', ョ: 'ヨ' };
    expect(kana.filter(character => character.kanaGroup === 'combined')).toHaveLength(33);

    for (const character of kana) {
      const { symbol } = character;
      const skills = library.getSkills(character);
      const { paths, points, numberPositions } = presentStrokes(library, symbol);
      expect(paths.length, symbol).toBeGreaterThan(0);
      expect(skills, symbol).toContain('writing');
      expect(skills.includes('vocabulary'), symbol).toBe(character.wordTexts.length > 0);
      expect(presentCard(library, learner, character)).toMatchObject({ strokeCount: paths.length, facts: `${script}, ${paths.length} strokes` });
      expect(numberPositions, symbol).toHaveLength(paths.length);
      expect(points.flat().every(({ x, y }) => x >= 0 && y >= 0 && x <= 109 && y <= 109), symbol).toBe(true);

      if (character.kanaGroup === 'combined') {
        const baseCount = library.getStrokes(symbol[0]).length;
        const suffixCount = library.getStrokes(fullSize[symbol[1]]).length;
        expect(paths, symbol).toHaveLength(baseCount + suffixCount);
        expect(points[0][0].x, symbol).toBeLessThan(points[baseCount][0].x);
        expect(library.getStrokes(symbol)).toBe(paths);
      } else {
        expect(paths).toHaveLength(character.strokeCount);
      }
    }
  });

  it('accepts the displayed strokes in order in both tracing and independent drawing', () => {
    for (const { symbol } of library.getKana(script)) {
      const { points } = presentStrokes(library, symbol);
      const options = {
        references: points,
        strokesToDraw: points.map((_, index) => index),
        tolerance: getTolerance('normal', 0.3),
        helpsWithOrder: false,
      };
      const tracing = new DrawingJudge({ ...options, isTraced: true });
      const freehand = new DrawingJudge({ ...options, isTraced: false });
      for (const stroke of points) {
        expect(tracing.judgeStroke(stroke).isAccepted, symbol).toBe(true);
      }
      expect(tracing.isFinished, symbol).toBe(true);
      expect(freehand.checkFreehandDrawing(points).drawing.comparison.score, symbol).toBe(1);
    }
  });
});
