import react from '@vitejs/plugin-react';
import { defineConfig } from 'vite';

export default defineConfig({
  plugins: [react()],
  base: './', // The address of the page changes with each match.
  build: { outDir: '../server/pages', emptyOutDir: true },
});
