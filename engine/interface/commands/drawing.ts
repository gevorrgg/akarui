/**
 * Writing a character: for the current question, or free practice of one character. The engine
 * judges each stroke against real stroke data (order, direction and shape), never by pixels.
 */
import type { DrawingSettings } from '../../core/settings.ts';
import { chooseDrawingMode, DrawingJudge, getTolerance, type DrawingMode } from '../../questions/drawingJudge.ts';
import type { DrawingQuestion, WordDrawingQuestion } from '../../questions/types.ts';
import type { QuestionStep } from '../../training/Session.ts';
import type { CommandTable, EngineContext } from '../EngineContext.ts';
import { presentStrokes } from '../presentation.ts';
import { EngineFailure, type EngineRequest } from '../protocol.ts';
import { readOptionalNumber, readPoints } from '../requests.ts';

/** Free practice is judged as for a fairly easy question. */
const PRACTICE_DIFFICULTY = 0.3;

interface DrawingPlan {
  symbol: string;
  strokesToDraw: number[] | undefined;
  mode: DrawingMode;
  tolerance: number;
  isTraced: boolean;
  allowsHints?: boolean;
}

export function createDrawingCommands(context: EngineContext): CommandTable {
  return {
    'drawing.start': request => startDrawing(context, request),
    'drawing.stroke': request => judgeStroke(context, request),
    'drawing.hint': request => giveDrawingHint(context, request),
    'drawing.check': request => checkFreehandDrawing(context, request),
    'drawing.undo': () => {
      const { judge } = context.requireDrawing();
      judge.undo();
      return { nextStrokeIndex: judge.nextStrokeIndex, drawnCount: judge.drawnCount };
    },
    'drawing.restart': () => restartDrawing(context),
  };
}

function startDrawing(context: EngineContext, request: EngineRequest): unknown {
  const preferences = context.requireLearner().settings.drawing;
  const practiceSymbol = typeof request.symbol === 'string' ? request.symbol : null;
  const plan = practiceSymbol ? planPractice(context, practiceSymbol, preferences) : planQuestionDrawing(context, preferences, readOptionalNumber(request, 'position') ?? 0);

  const strokes = presentStrokes(context.library, plan.symbol);
  const allStrokeIndexes = strokes.points.map((_, index) => index);
  const strokesToDraw = plan.strokesToDraw ?? allStrokeIndexes;
  const allowsHints = plan.allowsHints !== false;
  const judge = new DrawingJudge({
    references: strokes.points,
    strokesToDraw,
    tolerance: plan.tolerance,
    isTraced: plan.isTraced,
    helpsWithOrder: allowsHints && preferences.helpsWithOrder,
  });

  context.drawing = { judge, mode: plan.mode, allowsHints };
  const isPractice = plan.mode === 'practice';

  return {
    symbol: plan.symbol,
    mode: plan.mode,
    tolerance: plan.tolerance,
    isTraced: plan.isTraced,
    strokes,
    strokesToDraw,
    nextStrokeIndex: judge.nextStrokeIndex,
    ...(!allowsHints ? { allowsHints } : {}),
    showsGrid: preferences.showsGrid,
    showsDirection: plan.isTraced && preferences.showsDirection,
    canvasSize: preferences.canvasSize,
    clearsAutomatically: isPractice && preferences.clearsAutomatically,
  };
}

function planPractice(context: EngineContext, practiceSymbol: string, preferences: DrawingSettings): DrawingPlan {
  return {
    symbol: context.findCharacter(practiceSymbol).symbol,
    strokesToDraw: undefined,
    mode: 'practice',
    tolerance: getTolerance(preferences.strictness, PRACTICE_DIFFICULTY),
    isTraced: preferences.helpsWithOrder,
  };
}

/** @param position Which kanji of a word to draw: 0 for the first one that is drawn. */
function planQuestionDrawing(context: EngineContext, preferences: DrawingSettings, position: number): DrawingPlan {
  const step = context.requireQuestionStep(context.requireSession());
  const { question } = step;

  if (question.kind === 'word-drawing') {
    return planWordDrawing(question, preferences, position, step.isExam === true);
  }

  if (question.kind !== 'drawing') {
    throw new EngineFailure('invalid-request', 'The current question is not a drawing.');
  }

  return {
    symbol: question.symbol,
    strokesToDraw: question.strokesToDraw,
    ...describeQuestionDrawing(preferences, question, step),
  };
}

/** A neutral centre grid is not a model. Freehand introductions wait for Check but
 * allow a deliberate hint. Only exams forbid asking for a stroke. */
export function describeQuestionDrawing(preferences: DrawingSettings, question: DrawingQuestion, step: QuestionStep) {
  const freehand = step.introductionCheck === 'independent' || step.isExam;
  const mode: DrawingMode = freehand ? 'when-finished' : chooseDrawingMode(question, preferences.judging);

  return {
    mode,
    ...(step.isExam ? { allowsHints: false } : {}),
    tolerance: getTolerance(preferences.strictness, question.difficulty),
    isTraced: question.guidance === 'trace',
  };
}

function planWordDrawing(question: WordDrawingQuestion, preferences: DrawingSettings, position: number, isExam: boolean): DrawingPlan {
  const drawnPart = question.parts.filter(part => part.isDrawn)[position];

  if (!drawnPart) {
    throw new EngineFailure('invalid-request', 'The word has no such kanji to draw.');
  }

  return {
    symbol: drawnPart.text,
    strokesToDraw: undefined,
    mode: isExam ? 'when-finished' : chooseDrawingMode({ guidance: 'none', difficulty: question.difficulty }, preferences.judging),
    allowsHints: !isExam,
    tolerance: getTolerance(preferences.strictness, question.difficulty),
    isTraced: false,
  };
}

function judgeStroke(context: EngineContext, request: EngineRequest): unknown {
  const { judge, mode, allowsHints } = context.requireDrawing();

  if (!allowsHints || mode === 'when-finished') {
    throw new EngineFailure('invalid-request', 'Finish writing before checking the drawing.');
  }

  const points = readPoints(request.points, 'points');
  const verdict = judge.judgeStroke(points);

  return { ...verdict, drawnCount: judge.drawnCount, nextStrokeIndex: judge.nextStrokeIndex, isFinished: judge.isFinished };
}

function giveDrawingHint(context: EngineContext, request: EngineRequest): unknown {
  const { judge, mode, allowsHints } = context.requireDrawing();

  if (!allowsHints) {
    return { hintStrokeIndex: null };
  }

  const isFreehand = mode === 'when-finished';
  const freehandStrokeCount = readOptionalNumber(request, 'freehandStrokeCount') ?? 0;
  const hintStrokeIndex = judge.requestHint(isFreehand ? freehandStrokeCount : undefined);

  return { hintStrokeIndex };
}

function checkFreehandDrawing(context: EngineContext, request: EngineRequest): unknown {
  const { judge } = context.requireDrawing();

  if (!Array.isArray(request.strokes)) {
    throw new EngineFailure('invalid-request', '"strokes" must be a list of strokes.');
  }

  const inkStrokes = request.strokes.map((stroke, index) => readPoints(stroke, `strokes[${index}]`));

  return judge.checkFreehandDrawing(inkStrokes);
}

function restartDrawing(context: EngineContext): unknown {
  const { judge } = context.requireDrawing();
  judge.restart();

  return { nextStrokeIndex: judge.nextStrokeIndex };
}
