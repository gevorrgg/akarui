import { useEffect, useRef, useState } from 'react';
import { useApp, useLearner } from '../../app/AppContext.tsx';
import { CharacterCard } from '../../components/CharacterCard.tsx';
import { DrawingPad } from '../../components/DrawingPad.tsx';
import { chooseDrawingMode, getTolerance } from '../drawingJudge.ts';
import { Icon } from '../../components/Icon.tsx';
import { animateStrokes, DrawingGrid, StrokeDrawing } from '../../components/StrokeDrawing.tsx';
import type { CardRecallQuestion, CardRow, DrawingQuestion, ProofreadingQuestion, StrokeOrderQuestion } from '../types.ts';
import { PromptView } from './PromptView.tsx';
import type { QuestionViewProps } from './QuestionBody.tsx';

const ROW_NAMES: Record<CardRow, string> = { meaning: 'Meaning', on: 'On’yomi', kun: 'Kun’yomi' };

export function CardRecallView({ question, onAnswer, givenAnswer }: QuestionViewProps<CardRecallQuestion>) {
  const { library } = useApp();
  const { symbol, rows } = question;
  const [isTurned, setIsTurned] = useState(false);
  const [rememberedRows, setRememberedRows] = useState<CardRow[]>(rows);
  const isAnswered = givenAnswer !== undefined;

  function toggle(row: CardRow) {
    const isRemembered = rememberedRows.includes(row);
    setRememberedRows(isRemembered ? rememberedRows.filter(other => other !== row) : [...rememberedRows, row]);
  }

  if (isAnswered) {
    return <CharacterCard character={library.get(symbol)} />;
  }

  if (!isTurned) {
    return (
      <>
        <div className="prompt"><div className="big-character" lang="ja">{symbol}</div></div>
        <button type="button" className="button primary wide" autoFocus onClick={() => setIsTurned(true)}>Turn the card</button>
      </>
    );
  }

  return (
    <>
      <CharacterCard character={library.get(symbol)} />
      <p className="prompt-note">Leave selected what you remembered.</p>
      <div className="chips centered">
        {rows.map(row => (
          <button key={row} type="button" className="chip" aria-pressed={rememberedRows.includes(row)} onClick={() => toggle(row)}>{ROW_NAMES[row]}</button>
        ))}
      </div>
      <button type="button" className="button primary wide" autoFocus onClick={() => onAnswer(Object.fromEntries(rows.map(row => [row, rememberedRows.includes(row)])))}>
        Done
      </button>
    </>
  );
}

export function ProofreadingView({ question, onAnswer, givenAnswer }: QuestionViewProps<ProofreadingQuestion>) {
  const { symbol, rows, falseRow, correctText } = question;
  const isAnswered = givenAnswer !== undefined;
  const solution = falseRow ?? 'none';

  function getState(value: CardRow | 'none'): string {
    if (!isAnswered) {
      return '';
    }

    if (value === solution) {
      return 'right';
    }

    return value === givenAnswer ? 'wrong' : 'dimmed';
  }

  return (
    <>
      <div className="prompt"><div className="big-character" lang="ja">{symbol}</div></div>
      <div className="options">
        {rows.map(({ row, text }) => (
          <button key={row} type="button" className={`option labelled ${getState(row)}`} disabled={isAnswered} onClick={() => onAnswer(row)}>
            <small>{ROW_NAMES[row]}</small>
            <span lang={row === 'meaning' ? undefined : 'ja'}>{text}</span>
            {isAnswered && row === falseRow && <small>Should be {correctText}</small>}
          </button>
        ))}
        <button type="button" className={`option ${getState('none')}`} disabled={isAnswered} onClick={() => onAnswer('none')}>Everything is right</button>
      </div>
    </>
  );
}

export function DrawingView({ question, onAnswer, givenAnswer }: QuestionViewProps<DrawingQuestion>) {
  const { symbol, prompt, guidance, studyMilliseconds, strokesToDraw, difficulty } = question;
  const { drawing } = useLearner().settings;
  const [isStudying, setIsStudying] = useState(studyMilliseconds !== undefined);
  const isAnswered = givenAnswer !== undefined;

  useEffect(() => {
    if (studyMilliseconds === undefined) {
      return;
    }

    const timer = window.setTimeout(() => setIsStudying(false), studyMilliseconds);

    return () => window.clearTimeout(timer);
  }, [studyMilliseconds]);

  return (
    <>
      <div className="prompt compact"><PromptView prompt={prompt} /></div>
      {isStudying && !isAnswered ? (
        <div className="drawing-pad" data-size={drawing.canvasSize}>
          <StrokeDrawing symbol={symbol} />
          <button type="button" className="button quiet" onClick={() => setIsStudying(false)}>Cover it now</button>
        </div>
      ) : (
        <DrawingPad
          symbol={symbol}
          mode={chooseDrawingMode(question, drawing.judging)}
          isTraced={guidance === 'trace'}
          strokesToDraw={strokesToDraw}
          tolerance={getTolerance(drawing.strictness, difficulty)}
          isLocked={isAnswered}
          onFinished={onAnswer}
        />
      )}
    </>
  );
}

export function StrokeOrderView({ question, onAnswer, givenAnswer }: QuestionViewProps<StrokeOrderQuestion>) {
  const { library } = useApp();
  const { symbol, shownOrder, swappedStrokes } = question;
  const strokes = library.getStrokes(symbol);
  const groupRef = useRef<SVGGElement>(null);
  const [playCount, setPlayCount] = useState(0);
  const isAnswered = givenAnswer !== undefined;

  useEffect(() => {
    const controller = new AbortController();
    const paths = [...groupRef.current!.querySelectorAll('path')];
    const order = isAnswered ? strokes.map((_, index) => index) : shownOrder;
    void animateStrokes(order.map(index => paths[index]), controller.signal);

    return () => controller.abort();
  }, [playCount, isAnswered, shownOrder, strokes]);

  return (
    <div className="drawing-pad">
      <svg className="stroke-drawing" viewBox="0 0 109 109" role="group" aria-label="Tap a stroke">
        <DrawingGrid />
        <g ref={groupRef}>
          {strokes.map((path, index) => {
            const isSwapped = isAnswered && swappedStrokes.includes(index);

            return <path key={index} d={path} className={isSwapped ? 'stroke hint' : 'stroke'} />;
          })}
        </g>
        {!isAnswered && strokes.map((path, index) => <path key={index} d={path} className="stroke-target" onClick={() => onAnswer(index)} />)}
      </svg>
      <button type="button" className="button quiet" onClick={() => setPlayCount(playCount + 1)}>
        <Icon name="play" />
        {isAnswered ? 'Play the right order' : 'Play again'}
      </button>
    </div>
  );
}
