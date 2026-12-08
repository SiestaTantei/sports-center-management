import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { FileText, Search } from 'lucide-react';
import { auditLogsApi } from '../../api/endpoints';
import { dmyhm } from '../../lib/format';
import { Pager } from '../../components/Pager';
import { Empty, ErrorBox, SkeletonRows, useDebounced } from '../../components/ui';

export default function AuditLogsPage() {
  const [keyword, setKeyword] = useState('');
  const [page, setPage] = useState(1);
  const kw = useDebounced(keyword.trim(), 280);

  const logs = useQuery({
    queryKey: ['audit-logs', kw, page],
    queryFn: () => auditLogsApi.list({ keyword: kw || undefined, page, pageSize: 25 }),
    placeholderData: (p) => p,
  });

  return (
    <main className="page">
      <div className="page-head">
        <div>
          <h1 className="page-title">Nhật ký thao tác hệ thống (Audit Logs)</h1>
          <p className="page-sub">Truy vết đầy đủ lịch sử tạo Admin/Staff, khoá mở tài khoản, giao dịch và cấu hình hệ thống.</p>
        </div>
      </div>

      <div className="row">
        <div style={{ position: 'relative', flex: '1 1 300px' }}>
          <Search size={18} aria-hidden="true" style={{ position: 'absolute', left: 14, top: 14, color: 'var(--muted)' }} />
          <input
            className="input"
            style={{ paddingLeft: 42 }}
            placeholder="Tìm theo hành động (VD: ADMIN_CREATE_INTERNAL_USER), đối tượng, người thực hiện…"
            value={keyword}
            onChange={(e) => { setKeyword(e.target.value); setPage(1); }}
          />
        </div>
      </div>

      <section className="card card-tight" aria-label="Bảng nhật ký hệ thống">
        {logs.isLoading ? <div style={{ padding: 14 }}><SkeletonRows rows={6} /></div>
          : logs.isError ? <div style={{ padding: 14 }}><ErrorBox error={logs.error} onRetry={() => logs.refetch()} /></div>
          : !logs.data?.items.length ? (
            <Empty title="Không có bản ghi nhật ký phù hợp" icon={<FileText size={36} aria-hidden="true" />} />
          ) : (
            <>
              <div className="table-wrap">
                <table className="table" style={{ minWidth: 880 }}>
                  <thead>
                    <tr>
                      <th>Thời gian</th>
                      <th>Người thực hiện</th>
                      <th>Hành động</th>
                      <th>Đối tượng</th>
                      <th>Chi tiết thay đổi</th>
                    </tr>
                  </thead>
                  <tbody>
                    {logs.data.items.map((item) => (
                      <tr key={item.id}>
                        <td className="small muted nowrap">{dmyhm(item.createdAt)}</td>
                        <td>
                          <div className="strong">{item.actorName ?? (item.actorId ? `User #${item.actorId}` : 'Hệ thống')}</div>
                          {item.actorId && <div className="small muted">ID #{item.actorId}</div>}
                        </td>
                        <td><span className="badge badge-info mono">{item.action}</span></td>
                        <td className="small mono">{item.entityType} #{item.entityId}</td>
                        <td className="small mono muted" style={{ maxWidth: 380, overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap' }} title={item.newValues ?? ''}>
                          {item.newValues ?? item.oldValues ?? '—'}
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
              <div style={{ padding: '8px 14px 14px' }}>
                <Pager page={page} totalPages={logs.data.pagination.totalPages} onPage={setPage} />
              </div>
            </>
          )}
      </section>
    </main>
  );
}
