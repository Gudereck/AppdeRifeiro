import { defineConfig } from 'vite';
import react from '@vitejs/plugin-react';

// No `npm run dev`, /api vai para a API rodando com `dotnet run` (mesmo papel do Caddy em produção).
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
