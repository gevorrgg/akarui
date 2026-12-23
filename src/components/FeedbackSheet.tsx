/** The result of an answer: what was right, why, and when it comes back. */
import { useEffect, useRef, useState } from 'react';
import { useApp, useLearner } from '../app/AppContext.tsx';
import { getDisplayedReadings } from '../content/ContentLibrary.ts';
import { formatInterval } from '../core/dates.ts';
import type { Rating } from '../core/memory.ts';
import { withoutOkuriganaDot } from '../core/kana.ts';
import type { JudgedAnswer } from '../pages/SessionPage.tsx';
import type { Question } from '../questions/types.ts';
import { TRAP_EXPLANATIONS } from '../questions/traps.ts';
import { isPassed } from '../questions/evaluateAnswer.ts';
import { SpeakerButton } from './controls.tsx';
import { Reading } from './CharacterCard.tsx';

const RATINGS: { rating: Rating; label: string }[] = [
  { rating: 'again', label: 'Again' },
  { rating: 'hard', label: 'Hard' },
  { rating: 'good', label: 'Good' },
  { rating: 'easy', label: 'Easy' },
];

function getHeadline({ evaluation, hasGivenUp }: JudgedAnswer): string {
  if (evaluation.score >= 0.85) {
    return 'Correct';
  }

  if (isPassed(evaluation)) {
    return 'Mostly right';
  }

  return hasGivenUp ? 'Here is the answer' : 'Not this time';
}

function getTone({ evaluation }: JudgedAnswer): 'good' | 'fair' | 'missed' {
  if (evaluation.score >= 0.85) {
    return 'good';
  }

  return isPassed(evaluation) ? 'fair' : 'missed';
}

function CharacterLine({ symbol }: { symbol: string }) {
  const { library, openCharacter } = useApp();
  const learner = useLearner();
  const character = library.get(symbol);
  const { on, kun } = getDisplayedReadings(character, learner.getPreferredReadings(symbol));
  const isKanji = character.script === 'kanji';

  return (
    <div className="character-line">
      <button type="button" className="character-link" aria-label={`Open the card for ${symbol}`} onClick={() => openCharacter(symbol)}>
        <span className="symbol" lang="ja">{symbol}</span>
        <span>{isKanji ? character.meanings.slice(0, 2).join(', ') : character.romaji}</span>
      </button>
      {on && <span className="line-reading"><Reading reading={on} /><SpeakerButton text={on} label="Play on’yomi" /></span>}
      {kun && <span className="line-reading"><Reading reading={kun} /><SpeakerButton text={withoutOkuriganaDot(kun)} label="Play kun’yomi" /></span>}
    </div>
  );
}

function Confusion({ given }: { given: string }) {
  const { library } = useApp();
  const character = library.find(given);

  if (!character) {
    return null;
  }

  const description = character.script === 'kanji' ? character.meanings[0] : character.romaji;

  return <p>You chose <span lang="ja">{given}</span>: {description}.</p>;
}

interface FeedbackSheetProps {
  question: Question;
  judged: JudgedAnswer;
  /** Left out while only trying an exercise. */
  reason?: string;
  suggestedRating?: Rating;
  predictInterval?: (rating: Rating) => number;
  onContinue: (rating: Rating) => void;
}

export function FeedbackSheet({ question, judged, reason, suggestedRating, predictInterval, onContinue }: FeedbackSheetProps) {
  const { evaluation, hasGivenUp } = judged;
  const [chosenRating, setChosenRating] = useState<Rating | null>(null);
  const [showsReason, setShowsReason] = useState(false);
  const continueButton = useRef<HTMLButtonElement>(null);
  const rating = chosenRating ?? suggestedRating ?? 'good';
  const hasPassed = isPassed(evaluation);
  const [firstTrap] = evaluation.traps;
  const [firstConfusion] = evaluation.confusions;
  const note = evaluation.note || question.note;
  const canBeOverruled = question.kind === 'typing' && question.canBeOverruled && !hasPassed && !hasGivenUp;
  const isOverruled = canBeOverruled && chosenRating === 'good';

  useEffect(() => {
    // Not at once: the Enter that sent the answer must not also skip the result.
    const timer = window.setTimeout(() => continueButton.current?.focus({ preventScroll: true }), 120);

    return () => window.clearTimeout(timer);
  }, []);

  return (
    <aside className={`feedback raised ${isOverruled ? 'good' : getTone(judged)}`} role="status">
      <div className="feedback-text">
        <strong>{isOverruled ? 'Counted as correct' : getHeadline(judged)}</strong>
        {note && <p>{note}</p>}
        {!hasPassed && firstConfusion && <Confusion given={firstConfusion.given} />}
        {!hasPassed && firstTrap && <p>{TRAP_EXPLANATIONS[firstTrap].advice}</p>}
      </div>
      <CharacterLine symbol={question.symbol} />
      {predictInterval && hasPassed && (
        <div className="ratings" role="group" aria-label="How well did you know it?">
          {RATINGS.map(option => (
            <button key={option.rating} type="button" aria-pressed={option.rating === rating} onClick={() => setChosenRating(option.rating)}>
              {option.label}
              <small>{formatInterval(predictInterval(option.rating))}</small>
            </button>
          ))}
        </div>
      )}
      <div className="feedback-actions">
        {reason && <button type="button" className="text-button" aria-expanded={showsReason} onClick={() => setShowsReason(!showsReason)}>Why now?</button>}
        {canBeOverruled && !isOverruled && <button type="button" className="button quiet" onClick={() => setChosenRating('good')}>I was right</button>}
        <button ref={continueButton} type="button" className="button primary" onClick={() => onContinue(rating)}>Continue</button>
      </div>
      {showsReason && <p className="reason">{reason}</p>}
    </aside>
  );
}
