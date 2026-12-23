import { expect, test } from '@playwright/test';
import { ALL_EXERCISES } from '../src/exercises/index.ts';
import { collectErrors, expectNoSidewaysScrolling, installFakeVoice, openPage } from './helpers.ts';

const PAGE_COUNT = 9;

/** Every exercise must open, fit a narrow phone and show its result. */
for (let part = 0; part < PAGE_COUNT; part++) {
  const exercises = ALL_EXERCISES.filter((_, index) => index % PAGE_COUNT === part);

  test(`exercises, part ${part + 1}: ${exercises.map(({ id }) => id).join(', ')}`, async ({ page }) => {
    const errors = collectErrors(page);
    await page.setViewportSize({ width: 360, height: 700 });
    await installFakeVoice(page);

    for (const exercise of exercises) {
      await openPage(page, `trial/${exercise.id}`);
      await expect(page.locator('.question h1'), exercise.id).toBeVisible();
      await expectNoSidewaysScrolling(page);

      await page.getByRole('button', { name: 'I don’t know' }).click();
      await expect(page.locator('.feedback'), exercise.id).toBeVisible();
      await expectNoSidewaysScrolling(page);

      await page.getByRole('button', { name: 'Continue' }).click();
      await expect(page.locator('.feedback'), exercise.id).toHaveCount(0);
    }

    expect(errors).toEqual([]);
  });
}
