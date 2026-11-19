import { defineConfig } from 'vite';
import react from '@vitejs/plugin-react';

export default defineConfig({
  plugins: [react()],
  server: {
    port: 5173,
    host: true,
    // /api/... vai para a API .NET (dotnet run --project src/Cobranca.Api)
    proxy: {
      '/api': {
        target: 'http://localhost:5275',
        changeOrigin: true,
        rewrite: (caminho) => caminho.replace(/^\/api/, ''),
      },
    },
  },
});
