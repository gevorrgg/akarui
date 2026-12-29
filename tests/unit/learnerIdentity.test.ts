import { readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';
import { AVATAR_IDS, mergeIdentity, suggestIdentity } from '../../engine/core/identity.ts';
import { HarnessApp } from '../../tools/engineHarness.ts';
import { SCENARIO_START } from '../../tools/studyScenario.ts';

function openDevice(time = SCENARIO_START) {
  const device = new HarnessApp(time);
  device.open();
  return device;
}

function exportDevice(device: HarnessApp) {
  return device.call('backup.export').text as string;
}

function exchange(device: HarnessApp, ...texts: string[]) {
  return device.call('sync.merge', { texts });
}

// Tiny JPEG fixture. Native image cropping and display are checked in the platform tests.
const photo = '/9j/4AAQSkZJRgABAgAAAQABAAD//gARTGF2YzU4LjEzNC4xMDAA/9sAQwAIBAQEBAQFBQUFBQUGBgYGBgYGBgYGBgYGBwcHCAgIBwcHBgYHBwgICAgJCQkICAgICQkKCgoMDAsLDg4OEREU/8QATAABAQAAAAAAAAAAAAAAAAAAAAcBAQEAAAAAAAAAAAAAAAAAAAUHEAEAAAAAAAAAAAAAAAAAAAAAEQEAAAAAAAAAAAAAAAAAAAAA/8AAEQgACAAIAwEiAAIRAAMRAP/aAAwDAQACEQMRAD8AjgC/i3//2Q==';

describe('personal identity, independent of the active exercise profile', () => {
  it('ships exactly one distinct circular portrait per stable key, with a varied offline name pool', () => {
    const atlas = JSON.parse(readFileSync('public/content/avatars.json', 'utf8'));
    expect(Object.keys(atlas)).toEqual(AVATAR_IDS);
    expect(new Set(Object.values(atlas)).size).toBe(20);
    for (const id of AVATAR_IDS) {
      const png = Buffer.from(atlas[id], 'base64');
      expect(png.subarray(1, 4).toString()).toBe('PNG');
      expect(png.readUInt32BE(16)).toBe(240);
      expect(png.readUInt32BE(20)).toBe(240);
    }
    const names = new Set<string>();
    const avatars = new Set<string>();
    for (let seed = 0; seed < 30000; seed++) {
      const { name, avatarId } = suggestIdentity(seed);
      names.add(name);
      avatars.add(avatarId);
      if (name.endsWith(' Tanuki')) expect(avatarId).toBe('tanuki');
      if (name.endsWith(' Neko')) expect(avatarId).toBe('neko');
      if (name === 'Matcha Master') expect(avatarId).toBe('matcha');
    }
    expect(names.size).toBeGreaterThan(9000);
    expect(avatars.size).toBe(20);
  });

  it('creates a persistent default on first start and once when upgrading a populated v4 database', () => {
    const device = openDevice();
    const first = device.call('identity.get');
    expect(first).toMatchObject({ name: expect.any(String), illustration: expect.stringMatching(/^iVBOR/), photo: null });
    device.now += 86400000;
    device.open();
    expect(device.exchanges.at(-1)?.response.changes).toEqual([]);
    expect(device.call('identity.get')).toEqual(first);
    device.call('character.mark-known', { symbol: '日' });
    const progress = [...device.saved.characters.values()];
    delete device.saved.general!.identity;
    device.open();
    expect(device.exchanges.at(-1)?.response.changes.map(change => change.kind)).toEqual(['save-general']);
    expect(JSON.parse(exportDevice(device)).general.identity.createdAt).toBe(device.now);
    expect([...device.saved.characters.values()]).toEqual(progress);
    expect(device.saved.reviews).toEqual([]);
  });

  it('keeps dice and cancelled edits local, validates names and photos, and removes only a photo', () => {
    const device = openDevice();
    const current = device.call('identity.get');
    const offered = device.call('identity.suggest', { previousName: current.name });
    expect(offered.name).not.toBe(current.name);
    expect(device.call('identity.get')).toEqual(current);
    for (const name of [' ', '\n', 'a\nb', '\u200b', 'あ'.repeat(81)]) {
      expect(device.send('identity.save', { name })).toMatchObject({ ok: false, changes: [] });
    }
    for (const invalid of ['not a picture', '/9j/' + 'A'.repeat(131072), 7]) {
      expect(device.send('identity.save', { name: 'Any', photo: invalid })).toMatchObject({ ok: false, changes: [] });
    }
    const custom = device.call('identity.save', { name: '  あかり  ', photo });
    expect(custom).toEqual({ ...current, name: 'あかり', photo });
    const { name, avatarId, illustration } = offered;
    expect(device.call('identity.save', { name, avatarId })).toEqual({ name, avatarId, illustration, photo });
    expect(device.send('identity.save', { name, avatarId })).toMatchObject({ changes: [] });
    device.open();
    expect(device.call('identity.get').photo).toBe(photo);
    expect(device.call('identity.save', { name, photo: null })).toEqual(offered);
  });

  it('keeps the course, exercises, reviews, exam history and practice pins untouched, with no photo in statistics', () => {
    const device = openDevice();
    device.call('kana.mark-known', { script: 'hiragana' });
    device.call('deck.create', { name: 'My lesson', symbols: '日月' });
    device.call('quick.save', { ids: ['words', 'characters', 'handwriting', 'listening'] });
    const before = JSON.parse(exportDevice(device));
    const stats = device.call('statistics');
    const home = device.call('home');
    device.call('identity.save', { name: 'Mika', photo });
    expect(JSON.parse(exportDevice(device))).toEqual({
      ...before, general: { ...before.general, identity: expect.objectContaining({ name: 'Mika', photo }) },
    });
    expect(device.call('statistics')).toEqual(stats);
    expect(device.call('home')).toEqual(home);
    expect(JSON.stringify(device.exchanges.slice(-2))).not.toContain(photo);
    device.call('progress.erase');
    expect(device.call('identity.get')).toMatchObject({ name: 'Mika', photo });
  });

  it('keeps synced changes to untouched fields while the editor is open', () => {
    const phone = openDevice();
    const tablet = openDevice(SCENARIO_START + 1000);
    tablet.call('identity.save', { name: 'Sora', avatarId: 'sakura' });
    exchange(phone, exportDevice(tablet));
    const synced = phone.call('identity.get');
    expect(phone.call('identity.save', { photo })).toEqual({ ...synced, photo });
    exchange(tablet, exportDevice(phone));
    expect(tablet.call('identity.save', { name: 'Aoi' })).toMatchObject({ name: 'Aoi', avatarId: 'sakura', photo });
    expect(tablet.send('identity.save', {})).toMatchObject({ ok: true, changes: [] });
  });

  it('restores an existing identity exactly and retains the local one for old files', () => {
    const device = openDevice();
    const profile = device.call('identity.save', { name: 'Aki', photo });
    const text = exportDevice(device);
    const other = openDevice(SCENARIO_START + 8000);
    other.call('backup.import', { text });
    expect(other.call('identity.get')).toEqual(profile);
    const legacy = JSON.parse(text);
    legacy.general.identity = { ...legacy.general.identity, avatarId: '../unknown' };
    expect(other.send('backup.import', { text: JSON.stringify(legacy) })).toMatchObject({ ok: false, changes: [] });
    delete legacy.general.identity;
    other.call('backup.import', { text: JSON.stringify(legacy) });
    other.open();
    expect(other.call('identity.get')).toEqual(profile);
  });

  it('converges on the original default, then merges independent user edits without resurrecting deleted photos', () => {
    const first = openDevice();
    const second = openDevice(SCENARIO_START + 6000);
    const fresh = exportDevice(second);
    exchange(second, exportDevice(first));
    expect(second.call('identity.get')).toEqual(first.call('identity.get'));
    first.call('identity.save', { name: 'Miki', avatarId: 'tanuki' });
    second.call('identity.save', { name: second.call('identity.get').name, photo });
    const left = exportDevice(first);
    const right = exportDevice(second);
    exchange(first, fresh, right);
    exchange(second, left, fresh);
    expect(first.call('identity.get')).toMatchObject({ name: 'Miki', photo, avatarId: 'tanuki' });
    expect(first.call('identity.get')).toEqual(second.call('identity.get'));
    first.call('identity.save', { name: 'Miki', photo: null });
    exchange(second, exportDevice(first), right);
    expect(second.call('identity.get').photo).toBeNull();
    expect(exchange(first, right, left, fresh).hasChanges).toBe(false);
    const profile = first.saved.general!.identity!;
    const simultaneous = { ...profile, name: 'Aki', photo };
    expect(mergeIdentity(profile, simultaneous)).toEqual(mergeIdentity(simultaneous, profile));
    expect(mergeIdentity(profile, simultaneous).photo).toBeUndefined();
  });

  it('rolls back only a failed local transaction, without interrupting a practice session', () => {
    const device = openDevice();
    const original = device.call('identity.get');
    const stored = device.saved.general;
    device.call('session.start', { seed: 16 });
    device.call('identity.save', { name: 'Uncommitted' });
    device.saved.general = stored;
    expect(device.call('identity.rollback')).toEqual({ rolledBack: true });
    expect(device.call('identity.get')).toEqual(original);
    expect(device.call('session.continue')).toMatchObject({ kind: 'question' });
    device.call('identity.save', { name: 'Saved' });
    device.call('home');
    expect(device.call('identity.rollback')).toEqual({ rolledBack: false });
    expect(device.call('identity.get').name).toEqual('Saved');
  });
});
