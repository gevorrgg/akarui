/** Slider recommendations are read-only hints, not part of the learner's settings or profiles. */
import { describe, expect, test } from 'vitest';
import { createBuiltInProfiles, createProfile } from '../../engine/core/profiles.ts';
import type { SettingsSection } from '../../engine/interface/settingsSchema.ts';
import { HarnessApp } from '../../tools/engineHarness.ts';
import { SCENARIO_START } from '../../tools/studyScenario.ts';

function openSettings(previous?: HarnessApp): HarnessApp {
  const app = new HarnessApp(SCENARIO_START);
  app.saved.general = previous?.saved.general ?? null;
  app.open();

  return app;
}

describe('recommended slider values', () => {
  test('speech starts at normal speed without overwriting an existing slower preference', () => {
    const app = openSettings();
    expect(app.call('settings').values.sound.speed).toBe(1);
    app.call('settings.change', { group: 'sound', key: 'speed', value: 0.9 });
    expect(openSettings(app).call('settings').values.sound.speed).toBe(0.9);
  });

  test('every slider keeps its original default after the learner moves it and reopens the app', () => {
    const app = openSettings();
    const { sections, values } = app.call('settings');
    const changed = [];

    for (const section of sections as SettingsSection[]) {
      for (const { group, key, control } of section.settings) {
        if (control.type !== 'slider') {
          expect(control).not.toHaveProperty('recommended');
          continue;
        }

        expect(control.recommended).toBe(values[group][key]);
        const value = control.recommended === control.minimum ? control.maximum : control.minimum;
        app.call('settings.change', { group, key, value });
        changed.push({ group, key, value });
      }
    }

    expect(changed.map(({ key }) => key)).toEqual(expect.arrayContaining(['newPerDay', 'questionsPerDay', 'desiredRetention', 'speed', 'repetitions']));
    const reopened = openSettings(app);
    const settings = reopened.call('settings');
    expect(settings.sections).toEqual(sections);
    for (const { group, key, value } of changed) {
      expect(settings.values[group][key]).toBe(value);
    }
    expect(reopened.send('settings').changes).toEqual([]);
  });

  test('each built-in mix recommends its own original weights, including categories originally off', () => {
    const app = openSettings();
    const changedShares = { ...createProfile({}).categoryShares, writing: 95 };
    for (const { id } of createBuiltInProfiles()) {
      app.call('profile.save', { profile: { id, recallShare: 0, categoryShares: changedShares } });
    }

    const reopened = openSettings(app);
    for (const { id, recallShare, categoryShares } of createBuiltInProfiles()) {
      const detail = reopened.call('profile.get', { id });
      expect(detail.recommended, id).toEqual({ recallShare, categoryShares });
      expect(detail.profile, id).toMatchObject({ recallShare: 0, categoryShares: changedShares });
      expect(detail.profile).not.toHaveProperty('recommended');
    }
  });

  test('custom types suggest the balanced mix without changing the copied weights', () => {
    const app = openSettings();
    const { profile } = app.call('profile.copy', { id: 'writer' });
    const { recallShare, categoryShares } = createProfile({});
    const request = { id: profile.id };
    expect(app.call('profile.get', request)).toMatchObject({ profile, isBuiltIn: false, recommended: { recallShare, categoryShares } });
    expect(app.send('profile.get', request).changes).toEqual([]);
  });
});
