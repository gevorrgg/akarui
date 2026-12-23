import { useEffect, useMemo, useRef, useState } from 'react';
import { useApp } from '../app/AppContext.tsx';
import { placeStrokeNumbers } from '../core/strokeNumbers.ts';

const TIME_BETWEEN_STROKES = 90;

export function DrawingGrid() {
  return (
    <g className="grid">
      <path d="M54.5 3v103M3 54.5h103" />
    </g>
  );
}

function prefersReducedMotion(): boolean {
  const isTurnedOff = document.documentElement.dataset.animations === 'off';

  return isTurnedOff || window.matchMedia('(prefers-reduced-motion: reduce)').matches;
}

function wait(milliseconds: number): Promise<void> {
  return new Promise(resolve => setTimeout(resolve, milliseconds));
}

/** Draws strokes one after another. Resolves when finished; stops when the signal is aborted. */
export async function animateStrokes(paths: SVGPathElement[], signal: AbortSignal): Promise<void> {
  paths.forEach(path => { path.style.opacity = '0'; });

  for (const path of paths) {
    if (signal.aborted) {
      break;
    }

    path.style.opacity = '1';

    if (prefersReducedMotion()) {
      await wait(250);
      continue;
    }

    const length = path.getTotalLength();
    path.style.strokeDasharray = `${length} ${length}`;
    const animation = path.animate(
      [{ strokeDashoffset: length }, { strokeDashoffset: 0 }],
      { duration: 180 + length * 7, easing: 'ease-in-out', fill: 'backwards' },
    );
    signal.addEventListener('abort', () => animation.cancel(), { once: true });
    await animation.finished.catch(() => undefined);
    path.style.strokeDasharray = '';
    await wait(TIME_BETWEEN_STROKES);
  }

  paths.forEach(path => {
    path.style.opacity = '';
    path.style.strokeDasharray = '';
  });
}

interface StrokeDrawingProps {
  symbol: string;
  hiddenStrokes?: number[];
}

/** A character drawn from its stroke data, with some strokes left out if asked. */
export function StrokeDrawing({ symbol, hiddenStrokes = [] }: StrokeDrawingProps) {
  const { library } = useApp();
  const strokes = library.getStrokes(symbol);

  return (
    <svg className="stroke-drawing" viewBox="0 0 109 109" role="img" aria-label="Drawing of the character">
      <DrawingGrid />
      {strokes.map((path, index) => {
        const isHidden = hiddenStrokes.includes(index);

        return <path key={index} d={path} className={isHidden ? 'stroke missing' : 'stroke'} />;
      })}
    </svg>
  );
}

/** Plays the strokes in order. Tap to play again. */
export function StrokeOrderAnimation({ symbol }: { symbol: string }) {
  const { library } = useApp();
  const strokes = library.getStrokes(symbol);
  const numberPositions = useMemo(() => placeStrokeNumbers(strokes), [strokes]);
  const groupRef = useRef<SVGGElement>(null);
  const [playCount, setPlayCount] = useState(0);

  useEffect(() => {
    const controller = new AbortController();
    const paths = [...groupRef.current!.querySelectorAll('path')];
    void animateStrokes(paths, controller.signal);

    return () => controller.abort();
  }, [symbol, playCount]);

  return (
    <button type="button" className="stroke-animation" aria-label="Play the stroke order again" onClick={() => setPlayCount(playCount + 1)}>
      <svg className="stroke-drawing" viewBox="0 0 109 109" aria-hidden="true">
        <DrawingGrid />
        <g ref={groupRef}>{strokes.map((path, index) => <path key={`${playCount}-${index}`} d={path} className="stroke" />)}</g>
        {numberPositions.map(({ x, y }, index) => <text key={index} x={x} y={y} className="stroke-number">{index + 1}</text>)}
      </svg>
    </button>
  );
}
