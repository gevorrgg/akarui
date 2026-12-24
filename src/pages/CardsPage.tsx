import { useDeferredValue, useEffect, useState } from 'react';
import { useApp, useLearner } from '../app/AppContext.tsx';
import { CharacterTiles } from '../components/CharacterTiles.tsx';
import { SegmentedControl } from '../components/controls.tsx';
import { Icon } from '../components/Icon.tsx';
import { ALL_LEVELS, getLevelName } from '../content/ContentLibrary.ts';
import type { KanjiLevel, Script } from '../content/types.ts';
import { matchesFilter, searchCharacters, type CardFilter as Filter } from '../training/progress.ts';

const TILES_AT_ONCE = 240;

export function CardsPage() {
  const { library } = useApp();
  const learner = useLearner();
  const { study } = learner.settings;
  const [script, setScript] = useState<Script>(study.script);
  const [level, setLevel] = useState<KanjiLevel>(study.levels[0] ?? 5);
  const [filter, setFilter] = useState<Filter>('all');
  const [search, setSearch] = useState('');
  const [shownCount, setShownCount] = useState(TILES_AT_ONCE);
  const [isEverythingLoaded, setIsEverythingLoaded] = useState(false);
  const deferredSearch = useDeferredValue(search);
  const isSearching = deferredSearch.trim() !== '';

  useEffect(() => {
    if (isSearching && !isEverythingLoaded) {
      library.loadLevels(ALL_LEVELS).then(() => setIsEverythingLoaded(true)).catch(() => undefined);
    }
  }, [isSearching, isEverythingLoaded, library]);

  function listSymbols(): string[] {
    if (isSearching) {
      return searchCharacters(library, deferredSearch);
    }

    if (script === 'kanji') {
      return library.getSymbolsOfLevel(level);
    }

    return library.getKana(script).map(({ symbol }) => symbol);
  }

  const symbols = listSymbols().filter(symbol => matchesFilter(symbol, filter, learner, library, Date.now()));
  const hasMore = symbols.length > shownCount;
  const isStillSearching = isSearching && !isEverythingLoaded;

  return (
    <main className="page">
      <header className="page-header"><h1>Cards</h1></header>
      <label className="search-field raised">
        <Icon name="search" />
        <input type="search" placeholder="Kanji, reading or meaning" aria-label="Search characters" value={search} onChange={event => setSearch(event.target.value)} />
      </label>
      {!isSearching && (
        <div className="filters">
          <SegmentedControl<Script>
            label="Script"
            value={script}
            onChange={setScript}
            choices={[{ value: 'kanji', label: 'Kanji' }, { value: 'hiragana', label: 'Hiragana' }, { value: 'katakana', label: 'Katakana' }]}
          />
          {script === 'kanji' && (
            <SegmentedControl<KanjiLevel>
              label="Level"
              value={level}
              onChange={newLevel => {
                setLevel(newLevel);
                setShownCount(TILES_AT_ONCE);
              }}
              choices={ALL_LEVELS.map(value => ({ value, label: value === 0 ? 'Advanced' : getLevelName(value) }))}
            />
          )}
        </div>
      )}
      <div className="list-status">
        <span>{isStillSearching ? 'Searching…' : `${symbols.length} characters`}</span>
        <select aria-label="Show" value={filter} onChange={event => setFilter(event.target.value as Filter)}>
          <option value="all">All</option>
          <option value="studying">Learning</option>
          <option value="strong">Strong</option>
          <option value="unseen">Not started</option>
        </select>
      </div>
      <CharacterTiles symbols={symbols.slice(0, shownCount)} />
      {symbols.length === 0 && !isStillSearching && <p className="hint-text">Nothing here matches.</p>}
      {hasMore && <button type="button" className="button quiet wide" onClick={() => setShownCount(shownCount + TILES_AT_ONCE)}>Show more</button>}
    </main>
  );
}
