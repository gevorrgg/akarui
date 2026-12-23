import { defineConfig } from '@playwright/test';

const TEST_PORT = 8330;

export default defineConfig({
  testDir: 'e2e',
  fullyParallel: true,
  workers: 4,
  timeout: 45_000,
  use: { baseURL: `http://localhost:${TEST_PORT}/`, channel: 'chrome', serviceWorkers: 'block' },
  webServer: {
    // The learner's own copy may be running. This one only serves files, on another port, so both can.
    command: `node node_modules/vite/bin/vite.js preview --port ${TEST_PORT} --bypass-lock`,
    port: TEST_PORT,
    reuseExistingServer: true,
  },
});
