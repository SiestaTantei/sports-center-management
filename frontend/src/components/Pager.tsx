import { ChevronLeft, ChevronRight } from 'lucide-react';

export function Pager({ page, totalPages, onPage }: { page: number; totalPages: number; onPage: (p: number) => void }) {
  if (totalPages <= 1) return null;
  return (
    <nav className="row-between" aria-label="Phân trang" style={{ padding: '12px 14px' }}>
      <span className="small muted">Trang {page}/{totalPages}</span>
      <div className="row" style={{ ['--gap' as string]: '8px' }}>
        <button type="button" className="icon-btn" aria-label="Trang trước" disabled={page <= 1} onClick={() => onPage(page - 1)}><ChevronLeft size={18} /></button>
        <button type="button" className="icon-btn" aria-label="Trang sau" disabled={page >= totalPages} onClick={() => onPage(page + 1)}><ChevronRight size={18} /></button>
      </div>
    </nav>
  );
}
