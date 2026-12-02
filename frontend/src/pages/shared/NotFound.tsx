import { Link } from 'react-router-dom';
import { homeFor, useAuth } from '../../auth/authStore';

export default function NotFound() {
  const auth = useAuth();
  return (
    <main className="page" style={{ minHeight: '100%', justifyContent: 'center', alignItems: 'center', textAlign: 'center' }}>
      <p className="eyebrow">Lỗi 404</p>
      <h1 className="page-title">Không tìm thấy trang</h1>
      <p className="muted">Đường dẫn có thể đã thay đổi hoặc bạn không có quyền truy cập.</p>
      <Link to={homeFor(auth?.user.roleCode)} className="btn btn-primary">Về trang chính</Link>
    </main>
  );
}
