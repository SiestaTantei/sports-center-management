import { defineConfig, loadEnv } from 'vite';
import react from '@vitejs/plugin-react';

// Gọi API qua proxy cùng origin ⇒ không phụ thuộc CORS khi dev.
// Đổi địa chỉ API: tạo file frontend/.env.local với VITE_API_TARGET=http://localhost:xxxx
export default defineConfig(({ mode }) => {
  const env = loadEnv(mode, '.', 'VITE_');
  const target = env.VITE_API_TARGET || 'http://localhost:5158';
  return {
    plugins: [react()],
    server: {
      port: 5173,
      proxy: {
        '/api': { target, changeOrigin: true },
        '/mock-gateway': { target, changeOrigin: true },
        // SignalR (WebSocket) — realtime cho mọi trang.
        '/hubs': { target, changeOrigin: true, ws: true },
      },
    },
  };
});
