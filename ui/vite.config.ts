import { cpSync } from 'node:fs';
import react from '@vitejs/plugin-react';
import { defineConfig } from 'vite';
import { olderTelevisions } from './olderTelevisions';

const out = '../server/GameMaster.Server/wwwroot';

/** The pages of the games of other applications take the look of the table from there, under a name that never changes. */
const shareDesign = {
  name: 'share-design',
  closeBundle: () => cpSync('../design-system', `${out}/kit/design`, { recursive: true, filter: (path: string) => !/\.(md|html)$/.test(path) }),
};

export default defineConfig({
  plugins: [react(), shareDesign],
  css: { postcss: { plugins: [olderTelevisions] } },
  build: {
    // The shared screen also runs on televisions, with the web engine of their year.
    target: 'chrome76',
    outDir: out,
    emptyOutDir: true,
  },
  server: {
    fs: { allow: ['.', '../design-system'] },
    proxy: {
      '/ambiance/live': { target: 'http://localhost:5080', ws: true },
      '/room': { target: 'http://localhost:5080', ws: true },
      '/accounts': 'http://localhost:5080',
      '/extras': 'http://localhost:5080',
      '/lock': 'http://localhost:5080',
      '/table': 'http://localhost:5080',
      '/updates': 'http://localhost:5080',
    },
  },
});
