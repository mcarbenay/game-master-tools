import react from '@vitejs/plugin-react';
import { defineConfig } from 'vite';

export default defineConfig({
  plugins: [react()],
  build: { outDir: '../server/GameMaster.Server/wwwroot', emptyOutDir: true },
  server: {
    fs: { allow: ['.', '../design-system'] },
    proxy: {
      '/ambiance/direct': { target: 'http://localhost:5080', ws: true },
      '/salle': { target: 'http://localhost:5080', ws: true },
      '/comptes': 'http://localhost:5080',
      '/table': 'http://localhost:5080',
      '/mise-a-jour': 'http://localhost:5080',
    },
  },
});
