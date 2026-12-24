/**
 * Builds the learning engine for the native apps: one script without imports, which defines the
 * global AkaruiEngine. It must run in JavaScriptCore (Apple), QuickJS (Android) and Jint (Windows,
 * Linux), so it targets ES2022 and uses no browser or Node API.
 */
import { defineConfig } from 'vite';

export default defineConfig({
  publicDir: false,
  build: {
    outDir: 'engine-dist',
    emptyOutDir: true,
    target: 'es2022',
    minify: false,
    sourcemap: false,
    lib: {
      entry: 'engine/interface/main.ts',
      formats: ['iife'],
      name: 'AkaruiEngineBundle',
      fileName: () => 'akarui-engine.js',
    },
  },
});
