/** A custom lesson belongs to the script selected in the library, not the one studied on Learn. */
import { readFileSync } from 'node:fs';
import { describe, expect, test } from 'vitest';
import { DAY } from '../../engine/core/dates.ts';
import { toKatakana } from '../../engine/core/kana.ts';
import { Engine } from '../../engine/interface/Engine.ts';
import { getPerfectAnswer } from '../../engine/questions/evaluateAnswer.ts';
import { HarnessApp } from '../../tools/engineHarness.ts';
import { SCENARIO_START } from '../../tools/studyScenario.ts';

function openApp() {
  const app = new HarnessApp(SCENARIO_START);
  app.open();
  app.call('settings.change', { group: 'study', key: 'script', value: 'kanji' });

  return app;
}

function lessonSymbols(detail: { kanji: { symbol: string }[] }) {
  return detail.kanji.map(card => card.symbol);
}

function backup(app: HarnessApp): string {
  return app.call('backup.export').text;
}

describe.each(['hiragana', 'katakana'] as const)('custom %s lessons', script => {
  const otherScript = script === 'hiragana' ? 'katakana' : 'hiragana';
  const inScript = (text: string) => script === 'hiragana' ? text : toKatakana(text);
  const foreign = script === 'hiragana' ? /[ァ-ヺ]/u : /[ぁ-ゖ]/u;

  test('keeps ordered sounds and editor hints across create, search, edit and delete', () => {
    const app = openApp();
    const initial = app.call('decks', { script });
    const editor = initial.editor;
    expect(editor.placeholder).toBe(`Type or paste ${script}`);
    expect(editor.hint).toContain(inScript('きゃ'));
    const symbols = 'きゃ キャ, 日! きゃキャ きキ きゅキュ きょキョ きキ うウ';
    const created = app.call('deck.create', { script, name: '  Sounds  ', description: 'My morning practice', symbols });
    const { id } = created;
    expect(created).toMatchObject({
      script, editor, name: 'Sounds', isKana: true, isCustom: true, isNext: false, count: 5, countText: '5 kana',
      preview: inScript('きゃき'), kanaRowLengths: [1, 1, 2, 1], studyCount: 0,
    });
    expect(lessonSymbols(created)).toEqual(['きゃ', 'き', 'きゅ', 'きょ', 'う'].map(inScript));
    expect(app.call('decks', { script })).toMatchObject({ script, editor, custom: [{ id, script }], levels: initial.levels });
    for (const search of ['sounds', 'morning', 'KYU', inScript('きょ')]) {
      const found = app.call('decks', { script, search });
      expect(found).toMatchObject({ script, editor, isKana: true });
      expect(found.results).toContainEqual(expect.objectContaining({ id, script }));
    }
    for (const other of [otherScript, 'kanji']) {
      expect(app.call('decks', { script: other }).custom).toEqual([]);
      expect(app.call('decks', { script: other, search: 'sounds' }).results).not.toContainEqual(expect.objectContaining({ id }));
    }

    app.call('character.mark-known', { symbol: inScript('きゅ') });
    const edited = app.call('deck.save', { id, script, name: 'Revised', symbols: 'きゅキュ きゃキャ きゅキュ 月' });
    expect(edited).toMatchObject({
      id, name: 'Revised', description: 'My morning practice', script, count: 2, learnedCount: 1, preview: inScript('きゅ'), kanaRowLengths: [2],
    });
    expect(lessonSymbols(edited)).toEqual(['きゅ', 'きゃ'].map(inScript));
    expect(app.call('deck.save', { id, description: '' })).toMatchObject({ script, description: '', kanji: edited.kanji });
    expect(app.send('deck.study', { id }).ok).toBe(false);
    expect(app.send('deck.save', { id, script: otherScript })).toMatchObject({ ok: false, changes: [] });
    expect(app.send('deck.save', { id, symbols: [] })).toMatchObject({ ok: false, changes: [] });
    expect(lessonSymbols(app.call('deck', { id }))).toEqual(lessonSymbols(edited));
    expect(app.call('deck.save', { id, symbols: '' })).toMatchObject({ count: 0, kanji: [], kanaRowLengths: [] });
    app.call('deck.delete', { id });
    expect(app.call('decks', { script }).custom).toEqual([]);
    expect(app.saved.characters.has(inScript('きゅ'))).toBe(true);
    expect(app.call('home').script).toBe('kanji');
  });

  test('starts the first unfinished row in the entered order and keeps every visible choice in that alphabet', () => {
    const app = openApp();
    app.call('kana.mark-known', { script: otherScript });
    app.call('settings.change', { group: 'study', key: 'newPerDay', value: 2 });
    const created = app.call('deck.create', { name: 'Practice', script, symbols: inScript('きょ あ きゃ きゅ') });
    const symbols = lessonSymbols(created);
    const visible = (response: unknown) => JSON.stringify(response, (key, value) => {
      return ['mainSound', 'speakNow', 'speech'].includes(key) ? undefined : value;
    });
    expect(visible(created)).not.toMatch(foreign);

    for (const expected of [['きょ', 'きゃ'], ['あ'], ['きゅ']]) {
      const seen = [];
      let step = app.call('session.start', { symbols, seed: 3 });
      while (step.kind !== 'summary') {
        expect(visible(step)).not.toMatch(foreign);
        if (step.kind === 'introduction') {
          seen.push(step.card.symbol);
        } else if (step.kind === 'question') {
          if (step.question.kind === 'choice') {
            expect(step.question.options).toHaveLength(4);
          }
          const feedback = app.call('session.answer', { answer: getPerfectAnswer(step.question) });
          expect(visible(feedback)).not.toMatch(foreign);
        }
        step = app.call('session.continue');
      }
      expect(seen).toEqual(expected.map(inScript));
      app.now += DAY;
    }

    expect(app.call('home').script).toBe('kanji');
    const reading = app.call('reading.profile');
    expect(reading.characters).toContainEqual(expect.objectContaining({ symbol: inScript('きゃ') }));
    expect(reading.characters).not.toContainEqual(expect.objectContaining({ symbol: inScript('き') }));
    for (const exerciseId of ['romaji-kana', 'listen-kana']) {
      const step = app.call('session.start', { symbols, exerciseId, seed: 11 });
      expect(step.question.options).toHaveLength(4);
      expect(visible(step)).not.toMatch(foreign);
      app.call('session.close');
    }
  });
});

describe('storage and library access', () => {
  test('restores an old kanji lesson without a script and refuses mixed or unsupported saved lessons', () => {
    const app = openApp();
    const { id } = app.call('deck.create', { name: 'Days', symbols: '日月 日きゃキャ' });
    const saved = JSON.parse(backup(app));
    const [deck] = saved.general.decks;
    delete deck.script;
    const restored = openApp();
    restored.call('backup.import', { text: JSON.stringify(saved) });
    expect(lessonSymbols(restored.call('deck', { id }))).toEqual(['日', '月']);
    expect(restored.call('deck.save', { id, symbols: '水・日' })).toMatchObject({ script: 'kanji', preview: '水日' });
    expect(restored.call('deck.study', { id })).toMatchObject({ studyCount: 2 });
    expect(restored.send('deck.create', { name: 'Test', script: 'latin' })).toMatchObject({ ok: false, changes: [] });
    for (const script of ['hiragana', 'latin']) {
      deck.script = script;
      const text = JSON.stringify(saved);
      expect(restored.send('backup.import', { text })).toMatchObject({ ok: false, error: { code: 'invalid-backup' }, changes: [] });
      expect(restored.call('sync.merge', { texts: [text] })).toMatchObject({ unreadableFileCount: 1, hasChanges: false });
    }
  });

  test('different alphabets created at the same time survive sync, edits, restore and deletion', () => {
    const phone = openApp();
    const desktop = openApp();
    const first = phone.call('deck.create', { name: 'My lesson', script: 'hiragana', symbols: 'きゃきゅ' });
    const second = desktop.call('deck.create', { name: 'My lesson', script: 'katakana', symbols: 'ｷｬｷｭ' });
    expect(first.id).not.toBe(second.id);
    phone.call('sync.merge', { texts: [backup(desktop)] });
    expect(lessonSymbols(phone.call('deck', { id: second.id }))).toEqual(['キャ', 'キュ']);
    desktop.call('backup.import', { text: backup(phone) });
    expect(desktop.call('decks', { script: 'hiragana' }).custom).toMatchObject([{ script: 'hiragana', id: first.id }]);
    desktop.now++;
    desktop.call('deck.save', { id: first.id, symbols: 'ぎゅ' });
    desktop.call('deck.delete', { id: second.id });
    const texts = [backup(desktop)];
    expect(phone.call('sync.merge', { texts }).hasChanges).toBe(true);
    expect(phone.call('sync.merge', { texts }).hasChanges).toBe(false);
    expect(lessonSymbols(phone.call('deck', { id: first.id }))).toEqual(['ぎゅ']);
    expect(phone.call('decks', { script: 'katakana' }).custom).toEqual([]);
  });

  test('opening a custom lesson never builds the full catalogue, and repeated lists keep live progress', () => {
    const files: string[] = [];
    const engine = new Engine({
      readContent(name) {
        files.push(name);
        return readFileSync('public/content/' + name, 'utf8');
      },
      readReviews: () => '[]',
    });
    const call = (command: string, args = {}) => JSON.parse(engine.handle(JSON.stringify({ command, now: SCENARIO_START, ...args }))).result;
    call('open');
    files.length = 0;
    const { id } = call('deck.create', { name: 'Custom', script: 'hiragana', symbols: 'きゃ' });
    call('deck', { id });
    call('decks', { script: 'hiragana' });
    call('browse', { script: 'hiragana' });
    expect(files).toEqual([]);
    expect(call('decks', { script: 'kanji' }).levels[0].learnedCount).toBe(0);
    call('character.mark-known', { symbol: '日' });
    expect(call('decks', { script: 'kanji' }).levels[0].learnedCount).toBe(1);
    expect(files.filter(file => file === 'decks.json')).toHaveLength(1);
  });
});
