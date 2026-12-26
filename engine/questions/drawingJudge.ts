/**
 * Judges handwriting. Two different things are checked, and they are never mixed up:
 *
 *   stroke by stroke   each stroke is compared with the model stroke it should be, in order and direction
 *   when finished      the whole drawing is matched against the model afterwards
 *
 * Both compare the path of each stroke with KanjiVG data. Neither is handwriting recognition: they
 * tell whether the learner drew the strokes of this one kanji, not which kanji was drawn.
 *
 * Every app uses this module, so that a drawing is judged the same way on every device.
 */
import type { DrawingSettings } from '../core/settings.ts';
import { compareDrawing, compareStroke, type DrawingComparison } from '../core/strokeMatching.ts';
import type { Point } from '../core/strokePath.ts';
import type { DrawingQuestion, GuidedDrawing, UnguidedDrawing } from './types.ts';

/**
 * each-stroke: every stroke is judged as it is drawn.
 * when-finished: nothing is judged until the learner asks for it.
 * practice: like each-stroke, but it can be repeated and reports nothing.
 */
export type DrawingMode = 'each-stroke' | 'when-finished' | 'practice';

export type StrokeProblem = 'reversed' | 'out-of-order' | 'shape';

export interface StrokeVerdict {
  isAccepted: boolean;
  problem: StrokeProblem | null;
  message: string;
  /** The model stroke to show as help, or null when no help is due. */
  hintStrokeIndex: number | null;
  /** Set once the last stroke has been drawn. */
  finishedDrawing: GuidedDrawing | null;
}

export interface FreehandResult {
  drawing: UnguidedDrawing;
  /** For each stroke the learner drew: was it a recognised stroke, in the right order and direction? */
  acceptedStrokes: boolean[];
}

const MISSES_BEFORE_HELP = 2;
const STRICTNESS_FACTOR: Record<DrawingSettings['strictness'], number> = { relaxed: 1.3, normal: 1, strict: 0.75 };
const LATER_STROKE_TOLERANCE_FACTOR = 0.8;

/** How far a stroke may be from the model, in KanjiVG units (the grid is 109 wide). */
export function getTolerance(strictness: DrawingSettings['strictness'], difficulty: number): number {
  const baseTolerance = 22 - 8 * difficulty;

  return baseTolerance * STRICTNESS_FACTOR[strictness];
}

/** Tracing over a visible model is easier, so it may be judged a little more strictly. */
function getStrokeTolerance(tolerance: number, isTraced: boolean): number {
  if (!isTraced) {
    return tolerance;
  }

  return Math.max(13, tolerance - 3);
}

/** What decides how a drawing is judged. */
export type DrawingDemands = Pick<DrawingQuestion, 'guidance' | 'strokesToDraw' | 'studyMilliseconds' | 'difficulty'>;

/** Guided questions are always judged stroke by stroke; otherwise the learner's setting decides. */
export function chooseDrawingMode(question: DrawingDemands, judging: DrawingSettings['judging']): DrawingMode {
  const needsGuidance = question.guidance === 'trace' || question.strokesToDraw !== undefined;

  if (needsGuidance || judging === 'each-stroke') {
    return 'each-stroke';
  }

  if (judging === 'when-finished') {
    return 'when-finished';
  }

  const isWellKnown = question.difficulty > 0.6;
  const isDrawnFromMemory = question.studyMilliseconds === undefined;

  return isWellKnown && isDrawnFromMemory ? 'when-finished' : 'each-stroke';
}

export interface DrawingJudgeOptions {
  /** Every model stroke of the character, as points. */
  references: Point[][];
  /** Which strokes the learner draws, in order. The others are already there. */
  strokesToDraw: number[];
  tolerance: number;
  isTraced: boolean;
  /** Shows the next stroke after repeated misses. */
  helpsWithOrder: boolean;
}

export class DrawingJudge {
  private readonly options: DrawingJudgeOptions;
  private drawnStrokeCount = 0;
  private missCount = 0;
  private hintCount = 0;
  private outOfOrderCount = 0;
  private reversedCount = 0;
  private missesOnCurrentStroke = 0;

  constructor(options: DrawingJudgeOptions) {
    this.options = options;
  }

  get drawnCount(): number {
    return this.drawnStrokeCount;
  }

  get isFinished(): boolean {
    return this.drawnStrokeCount >= this.options.strokesToDraw.length;
  }

  /** The model stroke the learner should draw next, or null once everything is drawn. */
  get nextStrokeIndex(): number | null {
    if (this.isFinished) {
      return null;
    }

    return this.options.strokesToDraw[this.drawnStrokeCount];
  }

  /** Undo accepted ink, not the help and errors already observed for this attempt. */
  undo(): void {
    this.drawnStrokeCount = Math.max(0, this.drawnStrokeCount - 1);
    this.missesOnCurrentStroke = 0;
  }

  /** Judges one stroke of a stroke-by-stroke drawing. */
  judgeStroke(points: Point[]): StrokeVerdict {
    const expectedStrokeIndex = this.nextStrokeIndex;

    if (expectedStrokeIndex === null) {
      return { isAccepted: false, problem: null, message: '', hintStrokeIndex: null, finishedDrawing: null };
    }

    const { references, tolerance, isTraced } = this.options;
    const strokeTolerance = getStrokeTolerance(tolerance, isTraced);
    const comparison = compareStroke(points, references[expectedStrokeIndex], strokeTolerance);

    if (comparison.isMatch) {
      return this.acceptStroke();
    }

    return this.rejectStroke(points, comparison.isReversed);
  }

  private acceptStroke(): StrokeVerdict {
    this.drawnStrokeCount += 1;
    this.missesOnCurrentStroke = 0;

    if (!this.isFinished) {
      return { isAccepted: true, problem: null, message: '', hintStrokeIndex: null, finishedDrawing: null };
    }

    const finishedDrawing = this.describeGuidedDrawing();
    const isPerfect = finishedDrawing.missCount + finishedDrawing.hintCount === 0;
    const message = isPerfect ? 'Every stroke right.' : 'Finished.';

    return { isAccepted: true, problem: null, message, hintStrokeIndex: null, finishedDrawing };
  }

  private rejectStroke(points: Point[], isReversed: boolean): StrokeVerdict {
    this.missCount += 1;
    this.missesOnCurrentStroke += 1;

    const problem = this.identifyProblem(points, isReversed);

    if (problem === 'reversed') {
      this.reversedCount += 1;
    }

    if (problem === 'out-of-order') {
      this.outOfOrderCount += 1;
    }

    const hasMissedRepeatedly = this.missesOnCurrentStroke >= MISSES_BEFORE_HELP;
    const isHelpDue = this.options.helpsWithOrder && hasMissedRepeatedly;
    const hintStrokeIndex = isHelpDue ? this.nextStrokeIndex : null;

    return { isAccepted: false, problem, message: describeProblem(problem), hintStrokeIndex, finishedDrawing: null };
  }

  private identifyProblem(points: Point[], isReversed: boolean): StrokeProblem {
    if (isReversed) {
      return 'reversed';
    }

    const { references, strokesToDraw, tolerance } = this.options;
    const laterStrokeIndexes = strokesToDraw.slice(this.drawnStrokeCount + 1);
    const laterStrokeTolerance = tolerance * LATER_STROKE_TOLERANCE_FACTOR;

    const matchesALaterStroke = laterStrokeIndexes.some(strokeIndex => {
      return compareStroke(points, references[strokeIndex], laterStrokeTolerance).isMatch;
    });

    return matchesALaterStroke ? 'out-of-order' : 'shape';
  }

  private describeGuidedDrawing(): GuidedDrawing {
    return {
      kind: 'guided',
      strokeCount: this.options.strokesToDraw.length,
      missCount: this.missCount,
      hintCount: this.hintCount,
      outOfOrderCount: this.outOfOrderCount,
      reversedCount: this.reversedCount,
    };
  }

  /**
   * The learner asked to see a stroke. In a freehand drawing that is the stroke after the ones
   * drawn so far, so the caller says how many it has.
   */
  requestHint(freehandStrokeCount?: number): number | null {
    const { strokesToDraw } = this.options;

    if (strokesToDraw.length === 0) {
      return null;
    }

    this.hintCount += 1;

    if (freehandStrokeCount === undefined) {
      return this.nextStrokeIndex;
    }

    const lastPosition = strokesToDraw.length - 1;
    const position = Math.min(freehandStrokeCount, lastPosition);

    return strokesToDraw[position];
  }

  /** Judges a drawing that was made without feedback, once the learner asks for it. */
  checkFreehandDrawing(inkStrokes: Point[][]): FreehandResult {
    const { references, tolerance } = this.options;
    const comparison = compareDrawing(inkStrokes, references, tolerance);
    const drawing: UnguidedDrawing = { kind: 'unguided', hintCount: this.hintCount, comparison };

    return { drawing, acceptedStrokes: describeAcceptedStrokes(comparison) };
  }

  restart(): void {
    this.drawnStrokeCount = 0;
    this.missCount = 0;
    this.hintCount = 0;
    this.outOfOrderCount = 0;
    this.reversedCount = 0;
    this.missesOnCurrentStroke = 0;
  }
}

function describeProblem(problem: StrokeProblem): string {
  if (problem === 'reversed') {
    return 'Right stroke, wrong direction.';
  }

  if (problem === 'out-of-order') {
    return 'That stroke comes later.';
  }

  return 'Not quite. Try that stroke again.';
}

function describeAcceptedStrokes(comparison: DrawingComparison): boolean[] {
  return comparison.strokes.map(stroke => {
    const isRecognised = stroke.referenceIndex !== null;

    return isRecognised && !stroke.isReversed && !stroke.isOutOfOrder;
  });
}
