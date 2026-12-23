import { expect, type Page } from '@playwright/test';

declare global {
  interface Window {
    spokenTexts: string[];
  }
}

/** Test machines may lack a Japanese voice, so this one records what it is asked to say. */
export async function installFakeVoice(page: Page): Promise<void> {
  await page.addInitScript(() => {
    window.spokenTexts = [];
    const voice = { name: 'Test voice', lang: 'ja-JP' };
    const fakeSynthesis = {
      getVoices: () => [voice],
      speak: (utterance: { text: string }) => window.spokenTexts.push(utterance.text),
      cancel: () => undefined,
      addEventListener: () => undefined,
    };
    Object.defineProperty(window, 'speechSynthesis', { value: fakeSynthesis });
    Object.defineProperty(window, 'SpeechSynthesisUtterance', {
      value: class {
        text: string;

        constructor(text: string) {
          this.text = text;
        }
      },
    });
  });
}

export function getSpokenTexts(page: Page): Promise<string[]> {
  return page.evaluate(() => window.spokenTexts);
}

export function collectErrors(page: Page): string[] {
  const errors: string[] = [];
  page.on('pageerror', error => errors.push(error.message));
  page.on('console', message => {
    if (message.type() === 'error') {
      errors.push(message.text());
    }
  });

  return errors;
}

export async function openPage(page: Page, address: string): Promise<void> {
  await page.goto(`./#/${address}`);
  await expect(page.locator('.page, .session').first()).toBeVisible();
}

export async function expectNoSidewaysScrolling(page: Page): Promise<void> {
  const overflow = await page.evaluate(() => document.documentElement.scrollWidth - window.innerWidth);
  expect(overflow).toBeLessThanOrEqual(0);
}
