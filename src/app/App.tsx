import { useCallback, useEffect, useMemo, useState } from 'react';
import { CharacterSheet } from '../components/CharacterSheet.tsx';
import { Icon, type IconName } from '../components/Icon.tsx';
import type { Character } from '../content/types.ts';
import { AdvancedPage } from '../pages/AdvancedPage.tsx';
import { CardsPage } from '../pages/CardsPage.tsx';
import { ExercisesPage } from '../pages/ExercisesPage.tsx';
import { LearnPage } from '../pages/LearnPage.tsx';
import { ProgressPage } from '../pages/ProgressPage.tsx';
import { SessionPage, TrialPage } from '../pages/SessionPage.tsx';
import { SettingsPage } from '../pages/SettingsPage.tsx';
import { startStudyTimer } from '../services/studyTimer.ts';
import { AppContext, useLearner, type AppServices } from './AppContext.tsx';
import { useRoute, type Route } from './routes.ts';
import { startApp, type StartedApp } from './startApp.ts';

const TABS: { page: Route['page']; label: string; icon: IconName }[] = [
  { page: 'learn', label: 'Learn', icon: 'learn' },
  { page: 'cards', label: 'Cards', icon: 'cards' },
  { page: 'exercises', label: 'Exercises', icon: 'exercises' },
  { page: 'progress', label: 'Progress', icon: 'progress' },
  { page: 'settings', label: 'Settings', icon: 'settings' },
];

function TabBar({ currentPage }: { currentPage: Route['page'] }) {
  const activePage = currentPage === 'advanced' ? 'exercises' : currentPage;

  return (
    <nav className="tab-bar raised" aria-label="Main">
      {TABS.map(({ page, label, icon }) => (
        <a key={page} href={`#/${page}`} aria-current={page === activePage ? 'page' : undefined}>
          <Icon name={icon} />
          <span>{label}</span>
        </a>
      ))}
    </nav>
  );
}

function CurrentPage({ route }: { route: Route }) {
  switch (route.page) {
    case 'learn': return <LearnPage />;
    case 'cards': return <CardsPage />;
    case 'exercises': return <ExercisesPage />;
    case 'advanced': return <AdvancedPage />;
    case 'progress': return <ProgressPage />;
    case 'settings': return <SettingsPage />;
    case 'session': return <SessionPage key={route.symbols?.join() ?? 'all'} symbols={route.symbols} />;
    case 'trial': return <TrialPage key={route.exerciseId} exerciseId={route.exerciseId} />;
  }
}

/** Puts the learner's choices on the page, where the style sheets pick them up. */
function useAppearance(): void {
  const { appearance } = useLearner().settings;

  useEffect(() => {
    const { dataset } = document.documentElement;
    dataset.palette = appearance.palette;
    dataset.mode = appearance.colorMode;
    dataset.characterFont = appearance.characterFont;
    dataset.characterSize = appearance.characterSize;
    dataset.layout = appearance.layout;
    dataset.animations = appearance.usesAnimations ? 'on' : 'off';

    const pageColor = getComputedStyle(document.body).backgroundColor;
    document.querySelector('meta[name="theme-color"]')?.setAttribute('content', pageColor);
  }, [appearance]);
}

function RunningApp() {
  const route = useRoute();
  const isStudying = route.page === 'session' || route.page === 'trial';
  useAppearance();

  useEffect(() => {
    window.scrollTo(0, 0);
  }, [route.page]);

  return (
    <>
      <CurrentPage route={route} />
      {!isStudying && <TabBar currentPage={route.page} />}
    </>
  );
}

function StartScreen({ error }: { error: string | null }) {
  if (!error) {
    return <div className="empty-state" aria-busy="true"><span className="start-mark" lang="ja">筆</span></div>;
  }

  return (
    <div className="empty-state">
      <h1>Akarui could not start</h1>
      <p role="alert">{error}</p>
      <button type="button" className="button primary" onClick={() => window.location.reload()}>Try again</button>
    </div>
  );
}

export function App() {
  const [started, setStarted] = useState<StartedApp | null>(null);
  const [startError, setStartError] = useState<string | null>(null);
  const [hasSaveFailed, setHasSaveFailed] = useState(false);
  const [openedCharacter, setOpenedCharacter] = useState<Character | null>(null);

  useEffect(() => {
    let isCurrent = true;

    startApp(() => setHasSaveFailed(true))
      .then(app => isCurrent && setStarted(app))
      .catch((error: Error) => isCurrent && setStartError(error.message));

    return () => { isCurrent = false; };
  }, []);

  useEffect(() => started ? startStudyTimer(started.learner) : undefined, [started]);

  const openCharacter = useCallback((symbol: string) => {
    if (!started) {
      return;
    }

    const { library } = started;
    const level = library.getLevel(symbol);
    const levels = level === undefined ? [] : [level];
    library.loadLevels(levels)
      .then(() => setOpenedCharacter(library.find(symbol) ?? null))
      .catch(() => undefined);
  }, [started]);

  useEffect(() => {
    const closeCharacter = () => setOpenedCharacter(null);
    window.addEventListener('hashchange', closeCharacter);

    return () => window.removeEventListener('hashchange', closeCharacter);
  }, []);

  const services = useMemo<AppServices | null>(() => started && { ...started, openCharacter }, [started, openCharacter]);

  if (!services) {
    return <StartScreen error={startError} />;
  }

  return (
    <AppContext value={services}>
      {hasSaveFailed && <p className="notice save-warning" role="alert">Your progress could not be saved. Free up some space on this device, then reload.</p>}
      <RunningApp />
      {openedCharacter && <CharacterSheet key={openedCharacter.symbol} character={openedCharacter} onClose={() => setOpenedCharacter(null)} />}
    </AppContext>
  );
}
