import react from '@vitejs/plugin-react';
import { VitePWA } from 'vite-plugin-pwa';
import { defineConfig } from 'vitest/config';

/** Progress is stored per address, so the port must stay the same. */
const PORT = 8321;

export default defineConfig({
  // Relative addresses also work inside an iOS or Android app.
  base: './',
  plugins: [
    react(),
    VitePWA({
      registerType: 'autoUpdate',
      workbox: {
        globPatterns: ['**/*.{js,css,html,woff2,png,svg,json}'],
        maximumFileSizeToCacheInBytes: 8 * 1024 * 1024,
      },
      manifest: {
        name: 'Akarui: Japanese characters',
        short_name: 'Akarui',
        description: 'Learn kanji, hiragana and katakana by reading, hearing and writing them.',
        display: 'standalone',
        start_url: './',
        background_color: '#fafcff',
        theme_color: '#fafcff',
        icons: [
          { src: 'icons/icon-192.png', sizes: '192x192', type: 'image/png' },
          { src: 'icons/icon-512.png', sizes: '512x512', type: 'image/png' },
          { src: 'icons/icon-maskable-512.png', sizes: '512x512', type: 'image/png', purpose: 'maskable' },
        ],
      },
    }),
  ],
  server: { port: PORT, strictPort: true },
  preview: { port: PORT, strictPort: true },
  test: { include: ['tests/unit/**/*.test.ts'], testTimeout: 60_000 },
});
