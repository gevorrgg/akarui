import { expect, test, type Page } from '@playwright/test';
import { createSampleBackup } from '../tests/makeSampleBackup.ts';
import { collectErrors, expectNoSidewaysScrolling, getSpokenTexts, installFakeVoice, openPage } from './helpers.ts';

test.beforeEach(async ({ page }) => {
  await installFakeVoice(page);
});

async function answerSomehow(page: Page): Promise<void> {
  const giveUpButton = page.getByRole('button', { name: 'I don’t know' });
  await giveUpButton.click();
  await page.getByRole('button', { name: 'Continue' }).click();
}

test('one press starts learning, and the new kanji is spoken', async ({ page }) => {
  const errors = collectErrors(page);
  await openPage(page, 'learn');
  const heroSymbol = (await page.locator('.hero-character').textContent())!.trim();
  await page.getByRole('button', { name: 'Start learning' }).click();

  await expect(page.locator('.question-kind')).toHaveText('New kanji');
  await expect(page.locator('.character-card .big-character')).toHaveText(heroSymbol);
  await expect.poll(async () => (await getSpokenTexts(page)).at(-1)).toMatch(/^[ぁ-ん]+$/);
  await page.getByRole('button', { name: 'Got it' }).click();
  await expect(page.locator('.question h1')).toBeVisible();
  expect(errors).toEqual([]);
});

test('opening 人 says ひと and nothing else', async ({ page }) => {
  await openPage(page, 'cards');
  await page.getByRole('button', { name: /^人,/ }).click();
  await expect(page.locator('.sheet .big-character')).toHaveText('人');
  await expect.poll(async () => new Set(await getSpokenTexts(page))).toEqual(new Set(['ひと']));
});

test('going back closes an open character', async ({ page }) => {
  await openPage(page, 'learn');
  await openPage(page, 'cards');
  await page.getByRole('button', { name: /^人,/ }).click();
  await expect(page.locator('.sheet')).toBeVisible();
  await page.goBack();
  await expect(page.locator('.sheet')).toHaveCount(0);
});

test('progress survives a reload, and ending early shows a summary', async ({ page }) => {
  await openPage(page, 'session');
  await page.getByRole('button', { name: 'Got it' }).click();

  for (let step = 0; step < 4; step++) {
    const introduction = page.getByRole('button', { name: 'Got it' });

    if (await introduction.isVisible()) {
      await introduction.click();
    }

    await answerSomehow(page);
  }

  await page.getByRole('button', { name: 'End session' }).click();
  await expect(page.locator('h1')).toContainText('right');
  await page.reload();
  await openPage(page, 'learn');
  await expect(page.locator('.today-line')).toContainText('4 answers');
});

test.describe('hiragana and katakana', () => {
  for (const script of ['Hiragana', 'Katakana']) {
    test(`${script} can be studied`, async ({ page }) => {
      await openPage(page, 'learn');
      await page.getByRole('button', { name: script, exact: true }).click();
      await page.getByRole('button', { name: 'Start learning' }).click();
      await expect(page.locator('.question-kind')).toHaveText(`New ${script.toLowerCase()}`);
    });
  }
});

test('strokes drawn on the canvas are judged', async ({ page }) => {
  await openPage(page, 'cards');
  await page.getByRole('button', { name: /^一,/ }).click();
  await page.getByRole('button', { name: 'Draw', exact: true }).click();
  const canvas = page.locator('.sheet .drawing-pad > svg');
  await canvas.scrollIntoViewIfNeeded();
  await page.waitForTimeout(350);
  const box = (await canvas.boundingBox())!;
  const at = (x: number, y: number) => [box.x + (x / 109) * box.width, box.y + (y / 109) * box.height] as const;

  await page.mouse.move(...at(95, 52));
  await page.mouse.down();
  await page.mouse.move(...at(12, 55), { steps: 8 });
  await page.mouse.up();
  await expect(page.locator('.sheet .drawing-message')).toHaveText('Right stroke, wrong direction.');

  await page.mouse.move(...at(12, 55));
  await page.mouse.down();
  await page.mouse.move(...at(95, 52), { steps: 8 });
  await page.mouse.up();
  await expect(page.locator('.sheet .drawing-message')).toHaveText('Finished.');
});

test('time in the app is counted and shown', async ({ page }) => {
  await page.clock.install();
  await openPage(page, 'learn');

  for (let minute = 0; minute < 3; minute++) {
    await page.mouse.move(100 + minute * 10, 200);
    await page.clock.runFor(60_000);
  }

  await expect(page.locator('.today-line')).toContainText('3 min');
});

test('settings take effect and are remembered', async ({ page }) => {
  await openPage(page, 'settings');
  await page.getByRole('button', { name: 'Matcha' }).click();
  await page.getByLabel('Light or dark').selectOption('dark');
  await page.getByRole('switch', { name: 'Show the meaning' }).click();
  await page.getByRole('switch', { name: 'Show romaji' }).click();
  await page.waitForTimeout(200);
  await page.reload();

  await expect(page.locator('html')).toHaveAttribute('data-palette', 'matcha');
  await expect(page.locator('html')).toHaveAttribute('data-mode', 'dark');
  await openPage(page, 'cards');
  await page.getByRole('button', { name: /^水,/ }).click();
  await expect(page.locator('.sheet').getByText('Tap to show')).toBeVisible();
  await expect(page.locator('.sheet .romaji').last()).toHaveText('mizu');
});

test('the learner chooses the readings on the card', async ({ page }) => {
  await openPage(page, 'cards');
  await page.getByRole('button', { name: /^日,/ }).click();
  const chips = page.locator('.sheet .reading-choices').first().locator('.chip');
  const secondReading = (await chips.nth(1).textContent())!;
  await chips.nth(1).click();
  await expect(page.locator('.sheet .card-row', { hasText: 'On’yomi' }).locator('dd')).toHaveText(secondReading);
});

test('a session kind starts with one tap, and Advanced changes the mix', async ({ page }) => {
  await openPage(page, 'exercises');
  await page.getByRole('switch', { name: 'Include Writing' }).click();
  await page.getByRole('button', { name: /Advanced/ }).click();
  await expect(page.locator('.setting-row', { hasText: 'Writing' }).locator('output').first()).toHaveText('0%');
  await openPage(page, 'exercises');
  await page.getByRole('button', { name: /Handwriting/ }).click();
  await expect(page.locator('.session')).toBeVisible();
});

test('search finds kanji by meaning and reading', async ({ page }) => {
  await openPage(page, 'cards');
  await page.getByRole('searchbox').fill('water');
  await expect(page.locator('.character-tiles')).toContainText('水');
  await page.getByRole('searchbox').fill('taberu');
  await expect(page.locator('.character-tiles')).toContainText('食');
});

test('progress from the first version is taken over', async ({ page }) => {
  await page.goto('./content/index.json');
  await page.evaluate(() => {
    const memory = { s: 9, d: 5, t: Date.now() - 1000, n: 3, x: 0, p: 1, ok: true, by: 'trace', lastOk: 1 };
    const old = {
      v: 1, mem: { 人: { recognition: memory, meaning: memory, writing: memory } }, types: {}, traps: {}, confused: {},
      days: {}, tips: {}, log: [], profiles: null, active: 'smart',
    };
    localStorage.setItem('kanji-trainer.v1', JSON.stringify(old));
  });
  await openPage(page, 'progress');
  await expect(page.locator('.main-total', { hasText: 'Learned' }).locator('dd')).toHaveText('1');
});

test('with months of history every page fits, in light and dark', async ({ page }) => {
  const errors = collectErrors(page);
  const backup = await createSampleBackup();
  page.on('dialog', dialog => dialog.accept());
  await page.setViewportSize({ width: 360, height: 740 });
  await openPage(page, 'settings');
  await page.locator('input[type="file"]').setInputFiles({ name: 'backup.json', mimeType: 'application/json', buffer: Buffer.from(backup) });
  await expect(page.getByText('Backup restored.')).toBeVisible();

  for (const colorScheme of ['light', 'dark'] as const) {
    await page.emulateMedia({ colorScheme });

    for (const address of ['learn', 'cards', 'exercises', 'advanced', 'progress', 'settings', 'session']) {
      await openPage(page, address);
      await expectNoSidewaysScrolling(page);
    }
  }

  await openPage(page, 'progress');
  await page.getByRole('button', { name: 'Year' }).click();
  await page.getByRole('button', { name: 'Learned', exact: true }).click();
  await expect(page.locator('.chart-headline')).toContainText('learned');
  expect(errors).toEqual([]);
});
