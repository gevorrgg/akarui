import { defineConfig } from 'vitest/config';

/** The unit tests of the logic and the engine. */
export default defineConfig({
  test: { include: ['tests/unit/**/*.test.ts'], testTimeout: 60_000 },
});
