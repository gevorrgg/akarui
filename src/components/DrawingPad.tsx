import { useEffect, useMemo, useRef, useState, type PointerEvent, type ReactNode } from 'react';
import { useApp, useLearner } from '../app/AppContext.tsx';
import { getPathPoints, type Point } from '../core/strokePath.ts';
import { DrawingJudge, type DrawingMode } from '../questions/drawingJudge.ts';
import type { GuidedDrawing, UnguidedDrawing } from '../questions/types.ts';
import { Icon, type IconName } from './Icon.tsx';
import { animateStrokes, DrawingGrid } from './StrokeDrawing.tsx';

interface DrawingPadProps {
  symbol: string;
  mode: DrawingMode;
  isTraced?: boolean;
  /** The other strokes are already there. */
  strokesToDraw?: number[];
  /** How far a stroke may be from the model, in KanjiVG units. */
  tolerance: number;
  isLocked?: boolean;
  onFinished?: (drawing: GuidedDrawing | UnguidedDrawing) => void;
}

interface FreeStroke {
  points: Point[];
  isAccepted?: boolean;
}

function toPathData(points: Point[]): string {
  const coordinates = points.map(({ x, y }) => `${x.toFixed(1)} ${y.toFixed(1)}`);

  return `M${coordinates.join('L')}`;
}

/** A dot where the next stroke starts and an arrow the way it goes. */
function DirectionMark({ path }: { path: string }) {
  const points = getPathPoints(path);
  const start = points[0];
  const ahead = points[Math.min(points.length - 1, Math.ceil(points.length / 3))];
  const angle = (Math.atan2(ahead.y - start.y, ahead.x - start.x) * 180) / Math.PI;

  return (
    <g className="direction-mark" transform={`translate(${start.x} ${start.y})`}>
      <circle r="3.6" />
      <path d="M7 0h9M12.5-3.5L16 0l-3.5 3.5" transform={`rotate(${angle})`} />
    </g>
  );
}

function ToolButton({ icon, onClick, children }: { icon: IconName; onClick: () => void; children: ReactNode }) {
  return (
    <button type="button" className="button quiet" onClick={onClick}>
      <Icon name={icon} />
      {children}
    </button>
  );
}

export function DrawingPad(props: DrawingPadProps) {
  const { symbol, mode, isTraced = false, tolerance, isLocked = false, onFinished } = props;
  const { library } = useApp();
  const { drawing: preferences } = useLearner().settings;
  const strokes = library.getStrokes(symbol);
  const references = useMemo(() => strokes.map(getPathPoints), [strokes]);
  const strokesToDraw = useMemo(() => props.strokesToDraw ?? strokes.map((_, index) => index), [props.strokesToDraw, strokes]);

  const [drawnCount, setDrawnCount] = useState(0);
  const [freeStrokes, setFreeStrokes] = useState<FreeStroke[]>([]);
  const [missedStroke, setMissedStroke] = useState<Point[] | null>(null);
  const [shownHint, setShownHint] = useState<{ strokeIndex: number; id: number } | null>(null);
  const [message, setMessage] = useState('');
  const [isFinished, setIsFinished] = useState(false);
  const judge = useMemo(() => new DrawingJudge({
    references,
    strokesToDraw,
    tolerance,
    isTraced,
    helpsWithOrder: preferences.helpsWithOrder,
  }), [references, strokesToDraw, tolerance, isTraced, preferences.helpsWithOrder]);

  const svgRef = useRef<SVGSVGElement>(null);
  const liveInkRef = useRef<SVGPathElement>(null);
  const hintRef = useRef<SVGPathElement>(null);
  const liveStroke = useRef<{ pointerId: number; points: Point[] } | null>(null);
  const timers = useRef<number[]>([]);

  const isFreehand = mode === 'when-finished';
  const isDisabled = isLocked || isFinished;
  const nextStroke = strokesToDraw[isFreehand ? Math.min(freeStrokes.length, strokesToDraw.length - 1) : drawnCount];

  useEffect(() => () => timers.current.forEach(window.clearTimeout), []);

  useEffect(() => {
    if (!shownHint || !hintRef.current) {
      return;
    }

    const controller = new AbortController();
    void animateStrokes([hintRef.current], controller.signal).then(() => setShownHint(null));

    return () => controller.abort();
  }, [shownHint?.id]);

  function doLater(action: () => void, delay: number) {
    timers.current.push(window.setTimeout(action, delay));
  }

  function askForHint() {
    if (isDisabled) {
      return;
    }

    const freehandStrokeCount = isFreehand ? freeStrokes.length : undefined;
    const hintStrokeIndex = judge.requestHint(freehandStrokeCount);

    if (hintStrokeIndex !== null) {
      setShownHint({ strokeIndex: hintStrokeIndex, id: Date.now() });
    }
  }

  function startOver() {
    judge.restart();
    setDrawnCount(0);
    setFreeStrokes([]);
    setShownHint(null);
    setIsFinished(false);
    setMessage('');
  }

  // Following the pointer. The live line is updated directly: rendering for every movement would lag.

  function toDrawingPoint(event: { clientX: number; clientY: number }): Point {
    const matrix = svgRef.current!.getScreenCTM()!.inverse();

    return { x: event.clientX * matrix.a + matrix.e, y: event.clientY * matrix.d + matrix.f };
  }

  function startStroke(event: PointerEvent<SVGSVGElement>) {
    const isOtherMouseButton = event.pointerType === 'mouse' && event.button !== 0;

    if (isDisabled || liveStroke.current || isOtherMouseButton) {
      return;
    }

    event.preventDefault();
    event.currentTarget.setPointerCapture(event.pointerId);
    liveStroke.current = { pointerId: event.pointerId, points: [toDrawingPoint(event)] };
  }

  function continueStroke(event: PointerEvent<SVGSVGElement>) {
    if (liveStroke.current?.pointerId !== event.pointerId) {
      return;
    }

    const missedEvents = event.nativeEvent.getCoalescedEvents?.() ?? [];
    const events = missedEvents.length > 0 ? missedEvents : [event];
    liveStroke.current.points.push(...events.map(toDrawingPoint));
    liveInkRef.current!.setAttribute('d', toPathData(liveStroke.current.points));
  }

  function endStroke(event: PointerEvent<SVGSVGElement>) {
    if (liveStroke.current?.pointerId !== event.pointerId) {
      return;
    }

    const { points } = liveStroke.current;
    const isRealStroke = points.length >= 2 && event.type !== 'pointercancel';
    liveStroke.current = null;
    liveInkRef.current!.setAttribute('d', '');

    if (!isRealStroke) {
      return;
    }

    if (isFreehand) {
      setFreeStrokes([...freeStrokes, { points }]);
    } else {
      judgeStroke(points);
    }
  }

  function judgeStroke(points: Point[]) {
    const verdict = judge.judgeStroke(points);
    setDrawnCount(judge.drawnCount);
    setMessage(verdict.message);

    if (!verdict.isAccepted) {
      setMissedStroke(points);
      doLater(() => setMissedStroke(null), 380);
    }

    if (verdict.hintStrokeIndex !== null) {
      setShownHint({ strokeIndex: verdict.hintStrokeIndex, id: Date.now() });
    }

    if (verdict.finishedDrawing) {
      finishGuidedDrawing(verdict.finishedDrawing);
    }
  }

  function finishGuidedDrawing(drawing: GuidedDrawing) {
    setIsFinished(true);
    doLater(() => onFinished?.(drawing), 250);

    if (mode === 'practice' && preferences.clearsAutomatically) {
      doLater(startOver, 1200);
    }
  }

  function checkFreeDrawing() {
    const inkStrokes = freeStrokes.map(stroke => stroke.points);
    const { drawing, acceptedStrokes } = judge.checkFreehandDrawing(inkStrokes);
    setFreeStrokes(freeStrokes.map((stroke, index) => ({ ...stroke, isAccepted: acceptedStrokes[index] })));
    setIsFinished(true);
    setMessage('');
    onFinished?.(drawing);
  }

  function getModelStrokeClass(index: number): string {
    const position = strokesToDraw.indexOf(index);
    const isGiven = position < 0;
    const isDrawn = !isFreehand && position < drawnCount;

    if (isGiven) {
      return 'stroke given';
    }

    if (isDrawn) {
      return 'stroke';
    }

    if (isLocked || (isFreehand && isFinished)) {
      return 'stroke model';
    }

    return isTraced ? 'stroke ghost' : 'stroke unseen';
  }

  function getFreeStrokeClass({ isAccepted }: FreeStroke): string {
    if (isAccepted === undefined) {
      return 'ink';
    }

    return isAccepted ? 'ink good' : 'ink bad';
  }

  const showsDirection = isTraced && preferences.showsDirection && !isDisabled;
  const canStartOver = mode === 'practice' || (isFreehand && !isDisabled);

  return (
    <div className="drawing-pad" data-size={preferences.canvasSize}>
      <svg
        ref={svgRef}
        viewBox="0 0 109 109"
        role="img"
        aria-label="Drawing area"
        onPointerDown={startStroke}
        onPointerMove={continueStroke}
        onPointerUp={endStroke}
        onPointerCancel={endStroke}
      >
        {preferences.showsGrid && <DrawingGrid />}
        {strokes.map((path, index) => <path key={index} d={path} className={getModelStrokeClass(index)} />)}
        {freeStrokes.map((stroke, index) => <path key={index} d={toPathData(stroke.points)} className={getFreeStrokeClass(stroke)} />)}
        {missedStroke && <path d={toPathData(missedStroke)} className="ink missed" />}
        {shownHint && <path key={shownHint.id} ref={hintRef} d={strokes[shownHint.strokeIndex]} className="stroke hint" />}
        {showsDirection && <DirectionMark path={strokes[nextStroke]} />}
        <path ref={liveInkRef} className="ink" />
      </svg>
      <p className="drawing-message" aria-live="polite">{message}</p>
      {!isLocked && (
        <div className="drawing-tools">
          {!isDisabled && <ToolButton icon="hint" onClick={askForHint}>Hint</ToolButton>}
          {isFreehand && !isDisabled && <ToolButton icon="undo" onClick={() => setFreeStrokes(freeStrokes.slice(0, -1))}>Undo</ToolButton>}
          {canStartOver && <ToolButton icon="clear" onClick={startOver}>Clear</ToolButton>}
          {isFreehand && !isDisabled && (
            <button type="button" className="button primary" disabled={freeStrokes.length === 0} onClick={checkFreeDrawing}>Check</button>
          )}
        </div>
      )}
    </div>
  );
}
