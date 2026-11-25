import { defineConfig } from 'vite';
import react from '@vitejs/plugin-react';

// No desenvolvimento, /api vai para a API local (dotnet run), como o Caddy faz na VPS.
const api = process.env.API_URL ?? 'http://localhost:5275';

export default defineConfig({
  plugins: [react()],
  server: {
    port: 5173,
    host: true,
    proxy: {
      '/api': { target: api, changeOrigin: true, rewrite: (caminho) => caminho.replace(/^\/api/, '') },
    },
  },
});
