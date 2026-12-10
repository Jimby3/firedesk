/// <reference types="vitest" />
import { defineConfig } from 'vite';
import preact from '@preact/preset-vite';

const pc = 'http://10.0.0.221:47800';

export default defineConfig({
  plugins: [preact()],
  build: { target: 'chrome126', outDir: '../companion/src/FireDesk.Companion/wwwroot', emptyOutDir: true },
  server: { proxy: { '/ws': { target: pc, ws: true }, '/art': pc } },
  test: { environment: 'jsdom' },
});
