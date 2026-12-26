import { readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';
import type { ExportFile } from '../../engine/core/learnerData.ts';
import { Engine } from '../../engine/interface/Engine.ts';
import { HarnessApp } from '../../tools/engineHarness.ts';
import { SCENARIO_START } from '../../tools/studyScenario.ts';

function device() {
  const app = new HarnessApp(SCENARIO_START);
  app.open();

  return app;
}

function backup(app: HarnessApp): string {
  return app.call('backup.export').text;
}

function sync(app: HarnessApp, ...texts: string[]) {
  return app.call('sync.merge', { texts });
}

function myList(app: HarnessApp): string {
  return app.call('profile.get', { id: 'my-list' }).profile.customSymbols;
}

describe('validating a replacement before committing it', () => {
  it('refuses broken rows at inspection, import and sync without touching a running session', () => {
    const app = device();
    app.call('character.mark-known', { symbol: '日' });
    app.call('session.start', { seed: 1 });
    const saved = backup(app);
    const file: ExportFile = JSON.parse(saved);
    const { general, characters } = file;
    const broken = [
      { general: { ...general, days: null } },
      { general: { ...general, profiles: [] } },
      { general: { ...general, decks: [{ name: 'Missing ID' }] } },
      { general: { ...general, listChanges: { 日: { position: '3' } } } },
      { general: { ...general, settings: { study: { levels: [99] } } } },
      { general: { ...general, settings: { study: { newPerDay: 1.5 } } } },
      { general: { ...general, settings: { study: { script: 'unknown' } } } },
      { general: { ...general, settings: { study: { followsKanaCourse: 'false' } } } },
      { characters: [{ ...characters[0], memories: { meaning: { stability: -1 } } }] },
      { characters: [...characters, ...characters] },
      { words: [{ text: '日本', reading: {} }] },
      { reviews: [null] },
      { reviews: 'bad' },
      { version: '4' },
    ];
    const texts = broken.map(changes => JSON.stringify({ ...file, ...changes }));
    for (const text of texts) {
      for (const command of ['backup.inspect', 'backup.import']) {
        expect(app.send(command, { text })).toMatchObject({ ok: false, error: { code: 'invalid-backup' }, changes: [] });
      }
    }

    expect(sync(app, ...texts)).toMatchObject({ hasChanges: false, unreadableFileCount: texts.length });
    expect(backup(app)).toBe(saved);
    expect(app.call('home').hasStarted).toBe(true);
    expect(app.send('session.continue').ok).toBe(true);
  });

  it('keeps the old learner and session even if loading content for a valid replacement fails', () => {
    const engine = new Engine({
      readContent(name) {
        if (name === 'kanji-level-2.json') throw new Error('Content unavailable');
        return readFileSync('public/content/' + name, 'utf8');
      },
      readReviews: () => '[]',
    });
    const send = (command: string, args = {}) => JSON.parse(engine.handle(JSON.stringify({ command, now: SCENARIO_START, ...args })));
    send('open');
    send('character.mark-known', { symbol: '水' });
    send('session.start', { seed: 2 });
    const before = send('backup.export').result.text;
    const incoming = device();
    incoming.call('settings.change', { group: 'study', key: 'levels', value: [2] });
    const text = backup(incoming);

    expect(send('backup.inspect', { text }).ok).toBe(true);
    expect(send('backup.import', { text })).toMatchObject({ ok: false, changes: [], error: { message: 'Content unavailable' } });
    expect(send('backup.export').result.text).toBe(before);
    expect(send('session.continue').ok).toBe(true);
  });

  it('keeps readable files when another device is still copying, and accepts older exports', () => {
    const app = device();
    const remote = device();
    remote.call('character.mark-known', { symbol: '月' });
    const previous = { ...JSON.parse(backup(remote)), app: 'fude', version: 2, words: undefined, reviews: undefined };
    previous.general.version = 2;
    previous.general.settings.appearance.palette = 'persimmon';
    delete previous.general.repeatMarks;
    delete previous.general.decks;
    delete previous.general.settings.exercises;
    expect(sync(app, '{"app":', JSON.stringify(previous))).toMatchObject({ unreadableFileCount: 1, hasChanges: true });
    expect(app.saved.characters.has('月')).toBe(true);
    app.call('backup.import', { text: JSON.stringify(previous) });
    expect(app.saved.general!.settings.appearance.palette).toBe('blue');
  });
});

describe('syncing lessons and My list', () => {
  it('can reimport a lesson whose name matches a JavaScript property', () => {
    const app = device();
    app.call('deck.create', { name: 'constructor', symbols: '日' });
    app.call('backup.import', { text: backup(app) });
    expect(app.saved.general!.decks[0].name).toBe('constructor');
  });

  it('propagates renames, symbol edits and deletions even after a restart and replaying stale files', () => {
    const phone = device();
    const desktop = device();
    const { id } = phone.call('deck.create', { name: 'Original', symbols: '日月' });
    phone.call('deck.study', { id });
    const original = backup(phone);
    sync(desktop, original);
    expect(myList(desktop)).toBe('日月');
    phone.call('deck.save', { id, name: 'Renamed', symbols: '月水' });
    phone.call('character.toggle-list', { symbol: '水' });
    sync(desktop, backup(phone));
    expect(desktop.call('deck', { id })).toMatchObject({ name: 'Renamed', preview: '月水' });
    expect(myList(desktop)).toBe('日月水');

    desktop.call('deck.study', { id, add: false });
    desktop.call('deck.delete', { id });
    desktop.open();
    const deleted = backup(desktop);
    sync(phone, deleted, original);
    expect(phone.saved.general!.decks).toEqual([]);
    expect(myList(phone)).toBe('日');
    expect(sync(phone, original, deleted).hasChanges).toBe(false);
    expect(sync(desktop, backup(phone)).hasChanges).toBe(false);
  });

  it('keeps independent offline changes and resolves a simultaneous rename the same way on both devices', () => {
    const phone = device();
    const desktop = device();
    const { id } = phone.call('deck.create', { name: 'My lesson', symbols: '日' });
    phone.call('deck.study', { id });
    sync(desktop, backup(phone));
    phone.call('character.toggle-list', { symbol: '日' });
    phone.call('character.toggle-list', { symbol: '水' });
    desktop.call('character.toggle-list', { symbol: '月' });
    desktop.call('deck.save', { id, name: 'A' });
    phone.call('deck.save', { id, name: 'B' });
    const left = backup(phone);
    const right = backup(desktop);
    sync(phone, right);
    sync(desktop, left);

    expect(myList(phone)).toBe('月水');
    expect(myList(desktop)).toBe(myList(phone));
    expect(phone.saved.general!.decks).toEqual(desktop.saved.general!.decks);
    expect(sync(phone, right).hasChanges).toBe(false);
    expect(sync(desktop, left).hasChanges).toBe(false);
  });

  it('merges pre-metadata lists, honours later removals and does not revive deleted session types', () => {
    const app = device();
    const old = device();
    old.call('character.toggle-list', { symbol: '火' });
    const legacy = JSON.parse(backup(old));
    delete legacy.general.profileChangedAt;
    delete legacy.general.listChanges;
    const text = JSON.stringify(legacy);
    sync(app, text);
    expect(myList(app)).toBe('火');
    app.call('character.toggle-list', { symbol: '火' });
    const { profile } = app.call('profile.copy', { id: 'smart' });
    const other = device();
    sync(other, backup(app));
    other.call('profile.delete', { id: profile.id });
    sync(app, text, backup(other));
    expect(myList(app)).toBe('');
    expect(app.saved.general!.profiles.some(candidate => candidate.id === profile.id)).toBe(false);
    expect(app.saved.general!.activeProfileId).toBe('smart');
  });

  it('does not re-add removed kanji when another device changes the order', () => {
    const phone = device();
    const desktop = device();
    const { id } = phone.call('deck.create', { name: 'Days', symbols: '日月' });
    phone.call('deck.study', { id });
    sync(desktop, backup(phone));
    phone.call('character.toggle-list', { symbol: '日' });
    desktop.now += 1000;
    desktop.call('profile.save', { profile: { id: 'my-list', customSymbols: '水日月' } });
    sync(desktop, backup(phone));
    expect(myList(desktop)).toBe('水月');
    expect(sync(desktop, backup(phone)).hasChanges).toBe(false);
  });

  it('breaks ties in a list name independently of its membership', () => {
    const phone = device();
    const desktop = device();
    phone.call('character.toggle-list', { symbol: '日' });
    sync(desktop, backup(phone));
    phone.call('character.toggle-list', { symbol: '日' });
    desktop.call('profile.save', { profile: { id: 'my-list', name: 'A' } });
    const text = backup(phone);
    sync(desktop, text);
    expect(myList(desktop)).toBe('');
    expect(sync(desktop, text).hasChanges).toBe(false);
  });
});
