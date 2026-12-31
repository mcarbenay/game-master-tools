import react from '@vitejs/plugin-react';
import { defineConfig } from 'vite';

export default defineConfig({
  plugins: [react()],
  build: { outDir: '../server/GameMaster.Server/wwwroot', emptyOutDir: true },
  server: {
    fs: { allow: ['.', '../design-system'] },
    proxy: {
      '/ambiance/live': { target: 'http://localhost:5080', ws: true },
      '/room': { target: 'http://localhost:5080', ws: true },
      '/accounts': 'http://localhost:5080',
      '/table': 'http://localhost:5080',
      '/updates': 'http://localhost:5080',
    },
  },
});
