import { useEffect, useMemo, useState, type FormEvent } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Ban, Pencil, Plus, RotateCcw, Search } from 'lucide-react';
import { catalogApi } from '../../api/endpoints';
import { errorMessage } from '../../api/client';
import type { Sport } from '../../api/types';
import { dmy } from '../../lib/format';
import { Dialog, Empty, ErrorBox, SkeletonRows, Spinner, useDebounced, useToast } from '../../components/ui';
import { PageHeader } from '../../components/kit';

const CODE_RE = /^[A-Za-z0-9_-]{1,30}$/;

/** Gợi ý mã từ tên: bỏ dấu, viết hoa, nối bằng "_" — VD "Bơi lội" ⇒ "BOI_LOI". */
function suggestCode(name: string) {
  return name
    .normalize('NFD').replace(/[̀-ͯ]/g, '').replace(/đ/gi, 'D')
    .toUpperCase().replace(/[^A-Z0-9]+/g, '_').replace(/^_+|_+$/g, '')
    .slice(0, 30);
}

/** Làm mới mọi danh sách bộ môn (trang này + dropdown ở Lớp học / Lịch). */
function useInvalidateSports() {
  const qc = useQueryClient();
  return () => qc.invalidateQueries({ queryKey: ['sports'] });
}

export default function SportsPage() {
  const toast = useToast();
  const invalidate = useInvalidateSports();
  const [keyword, setKeyword] = useState('');
  const [status, setStatus] = useState<'' | 'true' | 'false'>('true');
  const kw = useDebounced(keyword.trim(), 300);
  const [form, setForm] = useState<{ editing?: Sport }>();
  const [deactivating, setDeactivating] = useState<Sport>();

  const sports = useQuery({
    queryKey: ['sports', 'admin', kw, status],
    queryFn: () => catalogApi.sportsAdmin({ keyword: kw || undefined, isActive: status === '' ? undefined : status === 'true' }),
    placeholderData: (p) => p,
  });

  const deactivate = useMutation({
    mutationFn: (s: Sport) => catalogApi.deactivateSport(s.sportId),
    onSuccess: (_, s) => { toast(`Đã ngừng bộ môn ${s.name}.`); invalidate(); setDeactivating(undefined); },
    onError: (e) => toast(errorMessage(e), 'error'),
  });

  const reactivate = useMutation({
    mutationFn: (s: Sport) => catalogApi.updateSport(s.sportId, { isActive: true }),
    onSuccess: (s) => { toast(`Đã mở lại bộ môn ${s.name}.`); invalidate(); },
    onError: (e) => toast(errorMessage(e), 'error'),
  });

  return (
    <main className="page">
      <PageHeader
        title="Bộ môn"
        description={<>{sports.data ? `${sports.data.length} bộ môn` : '…'} · bộ môn đang hoạt động mới được dùng khi tạo lớp.</>}
        actions={<button type="button" className="btn btn-primary" onClick={() => setForm({})}>
          <Plus size={18} aria-hidden="true" /> Tạo bộ môn
        </button>}
      />

      <div className="row">
        <div style={{ position: 'relative', flex: '1 1 260px' }}>
          <Search size={18} aria-hidden="true" style={{ position: 'absolute', left: 14, top: 14, color: 'var(--muted)' }} />
          <label htmlFor="sport-kw" className="sr-only">Tìm bộ môn</label>
          <input id="sport-kw" className="input" style={{ paddingLeft: 42 }} placeholder="Tìm theo tên hoặc mã bộ môn"
            value={keyword} onChange={(e) => setKeyword(e.target.value)} />
        </div>
        <div className="segmented" role="group" aria-label="Trạng thái bộ môn">
          {([['true', 'Đang hoạt động'], ['false', 'Đã ngừng'], ['', 'Tất cả']] as const).map(([v, l]) => (
            <button key={l} type="button" aria-pressed={status === v} onClick={() => setStatus(v)}>{l}</button>
          ))}
        </div>
      </div>

      <section className="card card-tight" aria-label="Danh sách bộ môn">
        {sports.isLoading ? <div style={{ padding: 16 }}><SkeletonRows /></div>
          : sports.isError ? <div style={{ padding: 16 }}><ErrorBox error={sports.error} onRetry={() => sports.refetch()} /></div>
          : !sports.data?.length ? (
            <Empty title={kw ? 'Không có bộ môn phù hợp'
              : status === 'false' ? 'Không có bộ môn nào đã ngừng'
              : status === 'true' ? 'Chưa có bộ môn nào đang hoạt động'
              : 'Chưa có bộ môn nào'}>
              {!kw && status !== 'false' && <button type="button" className="btn btn-sm btn-primary" onClick={() => setForm({})}><Plus size={14} aria-hidden="true" /> Tạo bộ môn</button>}
            </Empty>
          ) : (
            <div className="table-wrap">
              <table className="table">
                <thead><tr><th>Bộ môn</th><th>Mô tả</th><th>Ngày tạo</th><th>Trạng thái</th><th /></tr></thead>
                <tbody>
                  {sports.data.map((s) => (
                    <tr key={s.sportId}>
                      <td><div className="strong">{s.name}</div><div className="small muted">{s.code}</div></td>
                      <td className="muted">{s.description || '—'}</td>
                      <td className="nowrap">{dmy(s.createdAt)}</td>
                      <td>{s.isActive ? <span className="badge badge-success">Đang hoạt động</span> : <span className="badge badge-neutral">Đã ngừng</span>}</td>
                      <td className="right nowrap">
                        <button type="button" className="icon-btn" style={{ marginRight: 8 }} aria-label={`Sửa bộ môn ${s.name}`} title="Sửa"
                          onClick={() => setForm({ editing: s })}>
                          <Pencil size={16} />
                        </button>
                        {s.isActive ? (
                          <button type="button" className="icon-btn" aria-label={`Ngừng bộ môn ${s.name}`} title="Ngừng hoạt động"
                            onClick={() => setDeactivating(s)}>
                            <Ban size={16} />
                          </button>
                        ) : (
                          <button type="button" className="icon-btn" aria-label={`Mở lại bộ môn ${s.name}`} title="Mở lại"
                            disabled={reactivate.isPending} onClick={() => reactivate.mutate(s)}>
                            <RotateCcw size={16} />
                          </button>
                        )}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
      </section>

      <SportFormDialog open={!!form} editing={form?.editing} onClose={() => setForm(undefined)} onSaved={() => setForm(undefined)} />

      <Dialog open={!!deactivating} onClose={() => setDeactivating(undefined)} title={`Ngừng bộ môn ${deactivating?.name ?? ''}?`}
        actions={<>
          <button type="button" className="btn btn-ghost" onClick={() => setDeactivating(undefined)}>Huỷ</button>
          <button type="button" className="btn btn-danger" disabled={deactivate.isPending} onClick={() => deactivating && deactivate.mutate(deactivating)}>
            {deactivate.isPending && <Spinner />} Ngừng hoạt động
          </button>
        </>}>
        <p>Bộ môn sẽ không còn hiển thị khi tạo lớp mới. Các lớp và buổi học đã có vẫn giữ nguyên. Bạn có thể mở lại bất cứ lúc nào.</p>
      </Dialog>
    </main>
  );
}

type Form = { code: string; name: string; description: string };
const fromSport = (s?: Sport): Form => ({ code: s?.code ?? '', name: s?.name ?? '', description: s?.description ?? '' });

function SportFormDialog({ open, editing, onClose, onSaved }: {
  open: boolean;
  editing?: Sport;
  onClose: () => void;
  onSaved: (s: Sport) => void;
}) {
  const toast = useToast();
  const invalidate = useInvalidateSports();
  const [f, setF] = useState<Form>(() => fromSport(editing));
  const [codeTouched, setCodeTouched] = useState(false);
  const isEdit = !!editing;

  useEffect(() => {
    if (open) { setF(fromSport(editing)); setCodeTouched(!!editing); }
  }, [open, editing?.sportId]); // eslint-disable-line react-hooks/exhaustive-deps

  const set = <K extends keyof Form>(k: K, v: Form[K]) => setF((x) => ({ ...x, [k]: v }));

  const errors = useMemo(() => ({
    name: !f.name.trim() ? 'Nhập tên bộ môn.' : f.name.trim().length > 100 ? 'Tối đa 100 ký tự.' : '',
    code: !CODE_RE.test(f.code.trim()) ? 'Chỉ gồm chữ không dấu, số, "-" hoặc "_" (tối đa 30).' : '',
    description: f.description.length > 500 ? 'Tối đa 500 ký tự.' : '',
  }), [f]);
  const valid = Object.values(errors).every((e) => !e);

  const m = useMutation({
    mutationFn: () => {
      const body = {
        code: f.code.trim().toUpperCase(),
        name: f.name.trim(),
        description: f.description.trim() || null,
      };
      return isEdit ? catalogApi.updateSport(editing!.sportId, body) : catalogApi.createSport(body);
    },
    onSuccess: (s) => {
      toast(isEdit ? `Đã lưu bộ môn ${s.name}.` : `Đã tạo bộ môn ${s.name}.`);
      invalidate();
      onSaved(s);
    },
    onError: (e) => toast(errorMessage(e), 'error'),
  });

  const submit = (e: FormEvent) => {
    e.preventDefault();
    if (valid && !m.isPending) m.mutate();
  };

  return (
    <Dialog open={open} onClose={onClose} title={isEdit ? `Sửa bộ môn ${editing!.code}` : 'Tạo bộ môn mới'}
      actions={<>
        <button type="button" className="btn btn-ghost" onClick={onClose}>Huỷ</button>
        <button type="submit" form="sport-form" className="btn btn-primary" disabled={!valid || m.isPending}>
          {m.isPending && <Spinner />} {isEdit ? 'Lưu thay đổi' : 'Tạo bộ môn'}
        </button>
      </>}>
      <form id="sport-form" className="form-grid" onSubmit={submit}>
        <div className="field" style={{ gridColumn: '1 / -1' }}>
          <label className="label" htmlFor="sf-name">Tên bộ môn *</label>
          <input id="sf-name" className="input" autoFocus maxLength={100} value={f.name} placeholder="VD: Bơi lội"
            onChange={(e) => {
              const name = e.target.value;
              setF((x) => ({ ...x, name, code: codeTouched ? x.code : suggestCode(name) }));
            }} />
          {errors.name && f.name && <span className="field-error">{errors.name}</span>}
        </div>

        <div className="field" style={{ gridColumn: '1 / -1' }}>
          <label className="label" htmlFor="sf-code">Mã bộ môn *</label>
          <input id="sf-code" className="input" maxLength={30} value={f.code}
            onChange={(e) => { setCodeTouched(true); set('code', e.target.value.toUpperCase()); }} />
          {errors.code && f.code ? <span className="field-error">{errors.code}</span>
            : !isEdit && <span className="hint">Tự gợi ý theo tên — có thể sửa. Mã không được trùng.</span>}
        </div>

        <div className="field" style={{ gridColumn: '1 / -1' }}>
          <label className="label" htmlFor="sf-desc">Mô tả</label>
          <textarea id="sf-desc" className="input textarea" maxLength={500} value={f.description}
            onChange={(e) => set('description', e.target.value)} />
          {errors.description && <span className="field-error">{errors.description}</span>}
        </div>
      </form>
    </Dialog>
  );
}