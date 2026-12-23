import { useState } from 'react';
import { useApp } from '../../app/AppContext.tsx';
import { FuriganaSentence } from '../../components/Furigana.tsx';
import type { PairingQuestion, PassageQuestion, TilesQuestion } from '../types.ts';
import { PromptView, WordWithFurigana } from './PromptView.tsx';
import type { QuestionViewProps } from './QuestionBody.tsx';

type Side = 'left' | 'right';

export function PairingView({ question, onAnswer, givenAnswer }: QuestionViewProps<PairingQuestion>) {
  const { pairs, leftOrder, rightOrder, leftIsMarkup, showsReadings, rightIsJapanese } = question;
  const [selected, setSelected] = useState<{ side: Side; id: string } | null>(null);
  const [matchedIds, setMatchedIds] = useState<string[]>([]);
  const [mistakenIds, setMistakenIds] = useState<string[]>([]);
  const [rejectedKeys, setRejectedKeys] = useState<string[]>([]);
  const isAnswered = givenAnswer !== undefined;
  const pairsById = new Map(pairs.map(pair => [pair.id, pair]));

  function choose(side: Side, id: string) {
    const isUnavailable = isAnswered || matchedIds.includes(id);

    if (isUnavailable) {
      return;
    }

    if (!selected || selected.side === side) {
      setSelected({ side, id });
      setRejectedKeys([]);
      return;
    }

    setSelected(null);

    if (selected.id === id) {
      const newMatchedIds = [...matchedIds, id];
      setMatchedIds(newMatchedIds);

      if (newMatchedIds.length === pairs.length) {
        onAnswer({ mistakenIds });
      }

      return;
    }

    const leftId = side === 'left' ? id : selected.id;
    setMistakenIds([...new Set([...mistakenIds, leftId])]);
    setRejectedKeys([`${side}-${id}`, `${selected.side}-${selected.id}`]);
  }

  function getClassName(side: Side, id: string): string {
    if (matchedIds.includes(id)) {
      return 'option pair-tile right';
    }

    if (rejectedKeys.includes(`${side}-${id}`)) {
      return 'option pair-tile rejected';
    }

    const isSelected = selected?.side === side && selected.id === id;

    return isSelected ? 'option pair-tile chosen' : 'option pair-tile';
  }

  function renderLeft(id: string) {
    const { left } = pairsById.get(id)!;

    return leftIsMarkup ? <WordWithFurigana markup={left} showsReading={showsReadings || isAnswered} /> : <span lang="ja">{left}</span>;
  }

  return (
    <div className="pair-board">
      <div>
        {leftOrder.map(id => (
          <button key={id} type="button" className={`${getClassName('left', id)} word`} onClick={() => choose('left', id)}>{renderLeft(id)}</button>
        ))}
      </div>
      <div>
        {rightOrder.map(id => (
          <button key={id} type="button" className={`${getClassName('right', id)} ${rightIsJapanese ? 'word' : ''}`} onClick={() => choose('right', id)}>
            <span lang={rightIsJapanese ? 'ja' : undefined}>{pairsById.get(id)!.right}</span>
          </button>
        ))}
      </div>
    </div>
  );
}

export function TilesView({ question, onAnswer, givenAnswer }: QuestionViewProps<TilesQuestion>) {
  const { library } = useApp();
  const { prompt, tiles, solution, showsComponentNames } = question;
  const [chosenIndexes, setChosenIndexes] = useState<number[]>([]);
  const isAnswered = givenAnswer !== undefined;
  const isFull = chosenIndexes.length === solution.length;

  function add(index: number) {
    if (!isFull && !isAnswered) {
      setChosenIndexes([...chosenIndexes, index]);
    }
  }

  function remove(position: number) {
    if (!isAnswered) {
      setChosenIndexes(chosenIndexes.filter((_, index) => index !== position));
    }
  }

  return (
    <>
      <div className="prompt"><PromptView prompt={prompt} /></div>
      <div className="tile-slots">
        {solution.map((_, position) => {
          const tileIndex = chosenIndexes[position];
          const isFilled = tileIndex !== undefined;

          return (
            <button key={position} type="button" className={isFilled ? 'tile filled' : 'tile empty'} aria-label={isFilled ? `Remove ${tiles[tileIndex]}` : 'Empty'} disabled={!isFilled || isAnswered} onClick={() => remove(position)}>
              <span lang="ja">{isFilled ? tiles[tileIndex] : ''}</span>
            </button>
          );
        })}
      </div>
      {!isAnswered && (
        <>
          <div className="tile-supply">
            {tiles.map((tile, index) => (
              <button key={index} type="button" className="tile" disabled={chosenIndexes.includes(index)} onClick={() => add(index)}>
                <span lang="ja">{tile}</span>
                {showsComponentNames && <small>{library.getComponentName(tile)}</small>}
              </button>
            ))}
          </div>
          <button type="button" className="button primary wide" disabled={!isFull} onClick={() => onAnswer(chosenIndexes.map(index => tiles[index]))}>Check</button>
        </>
      )}
      {isAnswered && <p className="solution"><span>Answer</span><strong lang="ja">{solution.join(showsComponentNames ? ' + ' : '')}</strong></p>}
    </>
  );
}

export function PassageView({ question, onAnswer, givenAnswer }: QuestionViewProps<PassageQuestion>) {
  const { lines, goals } = question;
  const [foundSymbols, setFoundSymbols] = useState<Record<string, string>>({});
  const isAnswered = givenAnswer !== undefined;
  const currentGoal = goals[Object.keys(foundSymbols).length];

  function choose(letter: string) {
    if (isAnswered || !currentGoal) {
      return;
    }

    const updated = { ...foundSymbols, [currentGoal.symbol]: letter };
    const isLastGoal = Object.keys(updated).length === goals.length;
    setFoundSymbols(updated);

    if (isLastGoal) {
      onAnswer(updated);
    }
  }

  if (isAnswered) {
    return (
      <div className="passage">
        {lines.map(line => (
          <div key={line.translation}>
            <FuriganaSentence segments={line.segments} target="marked" />
            <p className="translation">{line.translation}</p>
          </div>
        ))}
        <p className="prompt-note">{goals.map(goal => `${goal.symbol} ${goal.meaning}`).join(' · ')}</p>
      </div>
    );
  }

  return (
    <>
      <p className="text-prompt">{currentGoal?.meaning}</p>
      <div className="passage">
        {lines.map(line => (
          <p key={line.translation} className="sentence" lang="ja">
            {line.segments.flatMap((segment, segmentIndex) => [...segment.text].map((letter, index) => {
              const key = `${segmentIndex}-${index}`;
              const isTappable = segment.reading !== null;

              return isTappable ? <button key={key} type="button" className="passage-letter" onClick={() => choose(letter)}>{letter}</button> : letter;
            }))}
          </p>
        ))}
      </div>
    </>
  );
}
