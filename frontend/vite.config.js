import { defineConfig } from 'vite';

// Proxy mọi request /api → backend ASP.NET Core (tránh CORS khi dev)
export default defineConfig({
  server: {
    port: 5173,
    proxy: {
      '/api': {
        target: 'http://localhost:5158',
        changeOrigin: true,
      },
    },
  },
});
