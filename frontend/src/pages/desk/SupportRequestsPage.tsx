import { useState, type FormEvent } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { LifeBuoy, Plus, Search, X } from 'lucide-react';
import { supportApi } from '../../api/endpoints';
import { errorMessage } from '../../api/client';
import type { SupportCategory, SupportPriority, SupportStatus, SupportTicket, UserResponse } from '../../api/types';
import { dmyhm, initials, supportCategoryLabel, supportPriority, supportStatus } from '../../lib/format';
import { MemberAutocomplete } from '../../components/MemberAutocomplete';
import { Pager } from '../../components/Pager';
import { Dialog, Empty, ErrorBox, SkeletonRows, Spinner, StatusBadge, useDebounced, useToast } from '../../components/ui';

export default function SupportRequestsPage() {
  const qc = useQueryClient();
  const toast = useToast();

  const [status, setStatus] = useState<SupportStatus | ''>('');
  const [priority, setPriority] = useState<SupportPriority | ''>('');
  const [keyword, setKeyword] = useState('');
  const [page, setPage] = useState(1);
  const kw = useDebounced(keyword.trim(), 280);

  const [creating, setCreating] = useState(false);
  const [selected, setSelected] = useState<SupportTicket>();

  const list = useQuery({
    queryKey: ['support-requests', status, priority, kw, page],
    queryFn: () => supportApi.list({ status, priority, keyword: kw || undefined, page, pageSize: 15 }),
    placeholderData: (p) => p,
  });

  return (
    <main className="page">
      <div className="page-head">
        <div>
          <h1 className="page-title">Yêu cầu hỗ trợ</h1>
          <p className="page-sub">Tiếp nhận phản ánh của hội viên tại quầy và cập nhật tiến độ xử lý (Pending → In Progress → Resolved).</p>
        </div>
        <button type="button" className="btn btn-primary" onClick={() => setCreating(true)}>
          <Plus size={18} aria-hidden="true" /> Tạo phiếu hỗ trợ
        </button>
      </div>

      <div className="row">
        <div style={{ position: 'relative', flex: '1 1 260px' }}>
          <Search size={18} aria-hidden="true" style={{ position: 'absolute', left: 14, top: 14, color: 'var(--muted)' }} />
          <input
            className="input"
            style={{ paddingLeft: 42 }}
            placeholder="Tìm mã phiếu, tiêu đề, tên hoặc SĐT hội viên…"
            value={keyword}
            onChange={(e) => { setKeyword(e.target.value); setPage(1); }}
          />
        </div>

        <select
          className="select"
          style={{ width: 'auto' }}
          value={priority}
          onChange={(e) => { setPriority(e.target.value as SupportPriority | ''); setPage(1); }}
        >
          <option value="">Mọi độ ưu tiên</option>
          <option value="URGENT">Khẩn cấp</option>
          <option value="HIGH">Cao</option>
          <option value="NORMAL">Bình thường</option>
          <option value="LOW">Thấp</option>
        </select>

        <div className="segmented" role="group" aria-label="Trạng thái xử lý">
          {([
            ['', 'Tất cả'],
            ['PENDING', 'Chờ xử lý'],
            ['IN_PROGRESS', 'Đang xử lý'],
            ['RESOLVED', 'Đã giải quyết'],
          ] as const).map(([v, label]) => (
            <button key={label} type="button" aria-pressed={status === v} onClick={() => { setStatus(v); setPage(1); }}>
              {label}
            </button>
          ))}
        </div>
      </div>

      <section className="card card-tight" aria-label="Danh sách phiếu hỗ trợ">
        {list.isLoading ? <div style={{ padding: 14 }}><SkeletonRows rows={4} /></div>
          : list.isError ? <div style={{ padding: 14 }}><ErrorBox error={list.error} onRetry={() => list.refetch()} /></div>
          : !list.data?.items.length ? (
            <Empty title="Chưa có phiếu yêu cầu hỗ trợ nào" icon={<LifeBuoy size={36} aria-hidden="true" />} />
          ) : (
            <>
              <div className="table-wrap">
                <table className="table" style={{ minWidth: 880 }}>
                  <thead>
                    <tr>
                      <th>Mã phiếu</th>
                      <th>Hội viên</th>
                      <th>Phân loại &amp; Tiêu đề</th>
                      <th>Ưu tiên</th>
                      <th>Trạng thái</th>
                      <th>Ngày tạo</th>
                      <th className="right">Xử lý</th>
                    </tr>
                  </thead>
                  <tbody>
                    {list.data.items.map((t) => (
                      <tr key={t.id}>
                        <td className="mono strong">{t.ticketCode}</td>
                        <td>
                          <div className="strong">{t.memberName}</div>
                          <div className="small muted">{t.memberPhone}{t.memberCode ? ` · #${t.memberCode}` : ''}</div>
                        </td>
                        <td>
                          <span className="badge badge-neutral" style={{ marginRight: 6 }}>
                            {supportCategoryLabel[t.category] ?? t.category}
                          </span>
                          <span className="strong">{t.subject}</span>
                          <div className="small muted" style={{ maxWidth: 320, overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap' }}>
                            {t.description}
                          </div>
                        </td>
                        <td><StatusBadge map={supportPriority} value={t.priority} /></td>
                        <td><StatusBadge map={supportStatus} value={t.status} /></td>
                        <td className="small muted nowrap">{dmyhm(t.createdAt)}</td>
                        <td className="right">
                          <button type="button" className="btn btn-sm btn-outline" onClick={() => setSelected(t)}>
                            Cập nhật
                          </button>
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
              <div style={{ padding: '8px 14px 14px' }}>
                <Pager page={page} totalPages={list.data.pagination.totalPages} onPage={setPage} />
              </div>
            </>
          )}
      </section>

      {creating && (
        <CreateTicketDialog
          onClose={() => setCreating(false)}
          onCreated={(t) => {
            setCreating(false);
            toast(`Đã ghi nhận phiếu hỗ trợ ${t.ticketCode}`);
            qc.invalidateQueries({ queryKey: ['support-requests'] });
          }}
        />
      )}

      {selected && (
        <ResolveTicketDialog
          ticket={selected}
          onClose={() => setSelected(undefined)}
          onUpdated={(t) => {
            setSelected(undefined);
            toast(`Đã cập nhật trạng thái phiếu ${t.ticketCode}`);
            qc.invalidateQueries({ queryKey: ['support-requests'] });
          }}
        />
      )}
    </main>
  );
}

function CreateTicketDialog({ onClose, onCreated }: { onClose: () => void; onCreated: (t: SupportTicket) => void }) {
  const toast = useToast();
  const [member, setMember] = useState<UserResponse>();
  const [category, setCategory] = useState<SupportCategory>('MEMBERSHIP');
  const [priority, setPriority] = useState<SupportPriority>('NORMAL');
  const [subject, setSubject] = useState('');
  const [description, setDescription] = useState('');

  const create = useMutation({
    mutationFn: () => supportApi.create({
      memberId: member!.userId,
      category,
      priority,
      subject: subject.trim(),
      description: description.trim(),
    }),
    onSuccess: onCreated,
    onError: (e) => toast(errorMessage(e), 'error'),
  });

  const submit = (e: FormEvent) => {
    e.preventDefault();
    if (!member) { toast('Vui lòng chọn hội viên gửi yêu cầu.', 'error'); return; }
    if (!subject.trim() || !description.trim()) { toast('Vui lòng nhập tiêu đề và nội dung chi tiết.', 'error'); return; }
    create.mutate();
  };

  return (
    <Dialog
      open
      onClose={onClose}
      title="Tạo phiếu yêu cầu hỗ trợ"
      actions={
        <>
          <button type="button" className="btn btn-ghost" onClick={onClose}>Huỷ</button>
          <button type="submit" form="create-ticket-form" className="btn btn-primary" disabled={create.isPending}>
            {create.isPending && <Spinner />} Lưu phiếu hỗ trợ
          </button>
        </>
      }
    >
      <form id="create-ticket-form" onSubmit={submit} className="stack" style={{ ['--gap' as string]: '12px' }}>
        <div className="field">
          <span className="label">Hội viên *</span>
          {!member ? (
            <MemberAutocomplete autoFocus onPick={setMember} />
          ) : (
            <div className="row" style={{ padding: '10px 12px', borderRadius: 10, background: 'var(--surface-2)', ['--gap' as string]: '10px' }}>
              <span className="avatar avatar-soft" style={{ width: 30, height: 30, fontSize: 12 }}>{initials(member.fullName)}</span>
              <div style={{ flex: 1 }}>
                <span className="strong">{member.fullName}</span> · <span className="small muted">{member.phone}</span>
              </div>
              <button type="button" className="icon-btn" onClick={() => setMember(undefined)}><X size={16} /></button>
            </div>
          )}
        </div>

        <div className="row" style={{ ['--gap' as string]: '12px' }}>
          <div className="field" style={{ flex: 1 }}>
            <label className="label" htmlFor="tk-cat">Phân loại</label>
            <select id="tk-cat" className="select" value={category} onChange={(e) => setCategory(e.target.value as SupportCategory)}>
              {(Object.entries(supportCategoryLabel) as [SupportCategory, string][]).map(([k, l]) => (
                <option key={k} value={k}>{l}</option>
              ))}
            </select>
          </div>
          <div className="field" style={{ flex: 1 }}>
            <label className="label" htmlFor="tk-pri">Mức độ ưu tiên</label>
            <select id="tk-pri" className="select" value={priority} onChange={(e) => setPriority(e.target.value as SupportPriority)}>
              <option value="LOW">Thấp</option>
              <option value="NORMAL">Bình thường</option>
              <option value="HIGH">Cao</option>
              <option value="URGENT">Khẩn cấp</option>
            </select>
          </div>
        </div>

        <div className="field">
          <label className="label" htmlFor="tk-sub">Tiêu đề yêu cầu *</label>
          <input id="tk-sub" className="input" required value={subject} onChange={(e) => setSubject(e.target.value)} placeholder="VD: Xin đổi lịch tập / Báo tủ đồ kẹt khoá…" />
        </div>

        <div className="field">
          <label className="label" htmlFor="tk-desc">Nội dung chi tiết *</label>
          <textarea
            id="tk-desc"
            className="input"
            style={{ minHeight: 90, paddingTop: 10 }}
            required
            value={description}
            onChange={(e) => setDescription(e.target.value)}
            placeholder="Ghi rõ nội dung hội viên phản ánh để ca sau nắm thông tin…"
          />
        </div>
      </form>
    </Dialog>
  );
}

function ResolveTicketDialog({
  ticket,
  onClose,
  onUpdated,
}: {
  ticket: SupportTicket;
  onClose: () => void;
  onUpdated: (t: SupportTicket) => void;
}) {
  const toast = useToast();
  const [status, setStatus] = useState<SupportStatus>(ticket.status);
  const [note, setNote] = useState(ticket.resolutionNote ?? '');

  const save = useMutation({
    mutationFn: () => supportApi.updateStatus(ticket.id, { status, resolutionNote: note.trim() || undefined }),
    onSuccess: onUpdated,
    onError: (e) => toast(errorMessage(e), 'error'),
  });

  return (
    <Dialog
      open
      onClose={onClose}
      title={`${ticket.ticketCode} · ${ticket.subject}`}
      actions={
        <>
          <button type="button" className="btn btn-ghost" onClick={onClose}>Đóng</button>
          <button type="button" className="btn btn-primary" disabled={save.isPending} onClick={() => save.mutate()}>
            {save.isPending && <Spinner />} Lưu trạng thái xử lý
          </button>
        </>
      }
    >
      <div className="stack" style={{ ['--gap' as string]: '12px' }}>
        <div className="small muted">
          Hội viên: <strong>{ticket.memberName}</strong> ({ticket.memberPhone}) · Tiếp nhận bởi: {ticket.createdByName} lúc {dmyhm(ticket.createdAt)}
        </div>
        <div style={{ padding: 12, borderRadius: 10, background: 'var(--surface-2)' }}>
          {ticket.description}
        </div>
        <div className="field">
          <label className="label" htmlFor="up-status">Trạng thái xử lý</label>
          <select id="up-status" className="select" value={status} onChange={(e) => setStatus(e.target.value as SupportStatus)}>
            <option value="PENDING">PENDING — Chờ xử lý</option>
            <option value="IN_PROGRESS">IN_PROGRESS — Đang xử lý</option>
            <option value="RESOLVED">RESOLVED — Đã giải quyết</option>
          </select>
        </div>
        <div className="field">
          <label className="label" htmlFor="up-note">
            Ghi chú kết quả xử lý {status === 'RESOLVED' ? '*' : '(tuỳ chọn)'}
          </label>
          <textarea
            id="up-note"
            className="input"
            style={{ minHeight: 80, paddingTop: 10 }}
            value={note}
            onChange={(e) => setNote(e.target.value)}
            placeholder="Nhập phương án đã hỗ trợ hội viên…"
          />
        </div>
      </div>
    </Dialog>
  );
}
