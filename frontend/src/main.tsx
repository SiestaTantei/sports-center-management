import { StrictMode } from 'react';
import { createRoot } from 'react-dom/client';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { RouterProvider } from 'react-router-dom';
import { ApiError } from './api/client';
import { authStore } from './auth/authStore';
import { ToastProvider } from './components/ui';
import { RealtimeBridge } from './lib/realtime';
import { router } from './router';
import './styles/global.css';

const queryClient = new QueryClient({
  defaultOptions: {
    queries: {
      staleTime: 30_000,
      refetchOnWindowFocus: true,
      // Lỗi nghiệp vụ (4xx) không cần thử lại; lỗi mạng thử lại 1 lần.
      retry: (count, err) => !(err instanceof ApiError && err.status >= 400 && err.status < 500) && count < 1,
    },
  },
});

// Cache query không gắn theo user — đổi tài khoản (đăng xuất/đăng nhập, kể cả ở tab khác)
// phải xoá sạch, nếu không màn hình hiện dữ liệu của người đăng nhập trước
// (vd: hội viên mới nhận 404 "chưa có gói" nhưng vẫn thấy gói cũ còn trong cache).
let cachedUserId = authStore.get()?.user.userId ?? null;
authStore.subscribe(() => {
  const userId = authStore.get()?.user.userId ?? null;
  if (userId !== cachedUserId) {
    cachedUserId = userId;
    queryClient.clear();
  }
});

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <QueryClientProvider client={queryClient}>
      <ToastProvider>
        <RealtimeBridge />
        <RouterProvider router={router} />
      </ToastProvider>
    </QueryClientProvider>
  </StrictMode>,
);
