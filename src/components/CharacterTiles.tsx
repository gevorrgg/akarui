import { useApp } from '../app/AppContext.tsx';
import { getOverallStrength } from '../training/progress.ts';

/** Characters as tiles, with a line that grows as they become familiar. */
export function CharacterTiles({ symbols }: { symbols: string[] }) {
  const { library, learner, openCharacter } = useApp();
  const now = Date.now();

  return (
    <div className="character-tiles">
      {symbols.map(symbol => {
        const isIntroduced = learner.isIntroduced(symbol);
        const strength = isIntroduced ? getOverallStrength(learner, library, symbol, now) : 0;
        const percentage = Math.round(strength * 100);
        const description = isIntroduced ? `${symbol}, ${percentage}% strong` : `${symbol}, not studied yet`;

        return (
          <button
            key={symbol}
            type="button"
            className={isIntroduced ? 'character-tile' : 'character-tile unseen'}
            style={{ '--strength': `${percentage}%` } as React.CSSProperties}
            lang="ja"
            aria-label={description}
            onClick={() => openCharacter(symbol)}
          >
            {symbol}
          </button>
        );
      })}
    </div>
  );
}
