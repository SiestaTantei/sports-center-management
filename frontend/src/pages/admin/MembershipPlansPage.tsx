import { useState, type FormEvent } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Ban, CalendarDays, Pencil, Plus, RotateCcw, Trash2 } from 'lucide-react';
import { errorMessage } from '../../api/client';
import { membershipApi } from '../../api/endpoints';
import type { CreateMembershipPlanRequest, Plan, UpdateMembershipPlanRequest } from '../../api/types';
import { parseBenefits, vnd } from '../../lib/format';
import { Badge, Dialog, Empty, ErrorBox, SkeletonRows, Spinner, useToast } from '../../components/ui';
import { PageHeader } from '../../components/kit';
import { Pager } from '../../components/Pager';

const PAGE_SIZE = 12;
type PlanStatusFilter = '' | 'true' | 'false';
type PlanForm = {
  code: string;
  name: string;
  description: string;
  durationDays: string;
  maxClasses: string;
  price: string;
  /** Mỗi dòng một quyền lợi. */
  benefits: string;
};
type PlanErrors = Partial<Record<keyof PlanForm, string>>;

const emptyForm: PlanForm = {
  code: '',
  name: '',
  description: '',
  durationDays: '30',
  maxClasses: '',
  price: '',
  benefits: '',
};

const MAX_BENEFITS = 6;
const MAX_BENEFIT_LENGTH = 100;
const benefitLines = (text: string) => text.split('\n').map((l) => l.trim()).filter(Boolean);

function formFromPlan(plan?: Plan): PlanForm {
  if (!plan) return { ...emptyForm };
  return {
    code: plan.code,
    name: plan.name,
    description: plan.description ?? '',
    durationDays: String(plan.durationDays),
    maxClasses: plan.maxClasses == null ? '' : String(plan.maxClasses),
    price: String(plan.price),
    benefits: parseBenefits(plan.benefits).join('\n'),
  };
}

const CODE_RE = /^[A-Za-z0-9_-]{1,30}$/;

export default function MembershipPlansPage() {
  const qc = useQueryClient();
  const toast = useToast();
  const [status, setStatus] = useState<PlanStatusFilter>('true');
  const [page, setPage] = useState(1);
  const [editing, setEditing] = useState<Plan>();
  const [formOpen, setFormOpen] = useState(false);
  const [statusTarget, setStatusTarget] = useState<Plan>();
  const [deleteTarget, setDeleteTarget] = useState<Plan>();

  const plans = useQuery({
    queryKey: ['admin-membership-plans', status, page],
    queryFn: () => membershipApi.adminPlans({
      page,
      pageSize: PAGE_SIZE,
      isActive: status === '' ? undefined : status === 'true',
    }),
    placeholderData: (previous) => previous,
  });

  const save = useMutation({
    mutationFn: ({ plan, form }: { plan?: Plan; form: PlanForm }) => {
      const durationDays = Number(form.durationDays);
      const price = Number(form.price);
      const maxClasses = form.maxClasses === '' ? null : Number(form.maxClasses);
      if (plan) {
        const body: UpdateMembershipPlanRequest = {
          name: form.name.trim(),
          description: form.description.trim(),
          durationDays,
          maxClasses: maxClasses ?? 0,
          price,
          benefits: benefitLines(form.benefits),
        };
        return membershipApi.updatePlan(plan.planId, body);
      }
      const body: CreateMembershipPlanRequest = {
        code: form.code.trim().toUpperCase(),
        name: form.name.trim(),
        description: form.description.trim(),
        durationDays,
        maxClasses,
        price,
        benefits: benefitLines(form.benefits),
      };
      return membershipApi.createPlan(body);
    },
    onSuccess: (plan) => {
      toast(editing ? 'Đã cập nhật gói ' + plan.name + '.' : 'Đã tạo gói ' + plan.name + '.');
      setFormOpen(false);
      setEditing(undefined);
      qc.invalidateQueries({ queryKey: ['admin-membership-plans'] });
      qc.invalidateQueries({ queryKey: ['plans'] });
    },
    onError: (error) => toast(errorMessage(error), 'error'),
  });

  const changeStatus = useMutation({
    mutationFn: (plan: Plan) => membershipApi.updatePlan(plan.planId, { isActive: !plan.isActive }),
    onSuccess: (plan) => {
      toast(plan.isActive ? 'Đã mở bán gói ' + plan.name + '.' : 'Đã ngừng bán gói ' + plan.name + '.');
      setStatusTarget(undefined);
      qc.invalidateQueries({ queryKey: ['admin-membership-plans'] });
      qc.invalidateQueries({ queryKey: ['plans'] });
    },
    onError: (error) => toast(errorMessage(error), 'error'),
  });

  const deletePlan = useMutation({
    mutationFn: (plan: Plan) => membershipApi.deletePlan(plan.planId),
    onSuccess: (_, plan) => {
      toast('Đã xóa vĩnh viễn gói ' + plan.name + '.');
      setDeleteTarget(undefined);
      setPage(1);
      qc.invalidateQueries({ queryKey: ['admin-membership-plans'] });
      qc.invalidateQueries({ queryKey: ['plans'] });
    },
    onError: (error) => toast(errorMessage(error), 'error'),
  });

  const openCreate = () => {
    setEditing(undefined);
    setFormOpen(true);
  };
  const openEdit = (plan: Plan) => {
    setEditing(plan);
    setFormOpen(true);
  };

  const rows = plans.data?.items ?? [];
  const pagination = plans.data?.pagination;

  return (
    <main className="page">
      <PageHeader
        title="Gói thành viên"
        description="Quản lý mức phí, thời hạn và số buổi trong từng gói tập."
        actions={<button type="button" className="btn btn-primary" onClick={openCreate}>
          <Plus size={18} aria-hidden="true" /> Tạo gói mới
        </button>}
      />

      <div className="segmented" role="group" aria-label="Lọc trạng thái gói">
        {([
          ['true', 'Đang mở bán'],
          ['false', 'Đã ngừng bán'],
          ['', 'Tất cả'],
        ] as const).map(([value, label]) => (
          <button key={label} type="button" aria-pressed={status === value}
            onClick={() => { setStatus(value); setPage(1); }}>
            {label}
          </button>
        ))}
      </div>

      <section className="card card-tight" aria-label="Danh sách gói thành viên">
        {plans.isLoading ? <div style={{ padding: 16 }}><SkeletonRows rows={5} /></div>
          : plans.isError ? <div style={{ padding: 16 }}><ErrorBox error={plans.error} onRetry={() => plans.refetch()} /></div>
            : rows.length === 0 ? (
              <Empty title={status === 'false' ? 'Không có gói nào đã ngừng bán'
                : status === 'true' ? 'Chưa có gói nào đang mở bán'
                : 'Chưa có gói thành viên nào'}>
                {status !== 'false' && (
                  <button type="button" className="btn btn-sm btn-primary" onClick={openCreate}>
                    <Plus size={14} aria-hidden="true" /> Tạo gói mới
                  </button>
                )}
              </Empty>
            ) : (
              <>
                <div className="table-wrap">
                  <table className="table">
                    <thead><tr>
                      <th>Gói</th><th className="num">Mức phí</th><th>Thời hạn</th>
                      <th>Số buổi</th><th>Trạng thái</th><th className="right">Thao tác</th>
                    </tr></thead>
                    <tbody>
                      {rows.map((plan) => (
                        <tr key={plan.planId}>
                          <td>
                            <div className="strong">{plan.name}</div>
                            <div className="small muted mono">{plan.code}</div>
                            {plan.description && <div className="small muted">{plan.description}</div>}
                          </td>
                          <td className="num strong">{vnd(plan.price)}</td>
                          <td><span className="row" style={{ ['--gap' as string]: '8px' }}><CalendarDays size={15} /> {plan.durationDays} ngày</span></td>
                          <td>{plan.maxClasses == null ? 'Không giới hạn' : plan.maxClasses + ' buổi'}</td>
                          <td><Badge tone={plan.isActive ? 'success' : 'neutral'}>{plan.isActive ? 'Đang mở bán' : 'Đã ngừng bán'}</Badge></td>
                          <td className="right nowrap">
                            <button type="button" className="icon-btn" title="Sửa gói" aria-label={'Sửa gói ' + plan.name}
                              onClick={() => openEdit(plan)}><Pencil size={16} aria-hidden="true" /></button>
                            {plan.isActive ? (
                              <button type="button" className="icon-btn" title="Ngừng bán" aria-label={'Ngừng bán gói ' + plan.name}
                                onClick={() => setStatusTarget(plan)}><Ban size={16} aria-hidden="true" /></button>
                            ) : (
                              <button type="button" className="icon-btn" title="Mở bán lại" aria-label={'Mở bán lại gói ' + plan.name}
                                disabled={changeStatus.isPending} onClick={() => changeStatus.mutate(plan)}>
                                <RotateCcw size={16} aria-hidden="true" />
                              </button>
                            )}
                            <button type="button" className="icon-btn" title="Xóa vĩnh viễn" aria-label={'Xóa gói ' + plan.name}
                              disabled={deletePlan.isPending} onClick={() => setDeleteTarget(plan)}>
                              <Trash2 size={16} aria-hidden="true" />
                            </button>
                          </td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
                {pagination && pagination.totalPages > 1 && (
                  <div style={{ padding: '8px 16px 16px' }}>
                    <Pager page={page} totalPages={pagination.totalPages} onPage={setPage} />
                  </div>
                )}
              </>
            )}
      </section>

      <PlanFormDialog key={formOpen ? (editing?.planId ?? 'new-plan') : 'closed'} open={formOpen} editing={editing}
        saving={save.isPending}
        onClose={() => { setFormOpen(false); setEditing(undefined); }}
        onSave={(form) => save.mutate({ plan: editing, form })} />

      <Dialog open={!!statusTarget} onClose={() => setStatusTarget(undefined)}
        title={'Ngừng bán gói ' + (statusTarget?.name ?? '') + '?'}
        actions={<>
          <button type="button" className="btn btn-ghost" onClick={() => setStatusTarget(undefined)}>Huỷ</button>
          <button type="button" className="btn btn-danger" disabled={changeStatus.isPending}
            onClick={() => statusTarget && changeStatus.mutate(statusTarget)}>
            {changeStatus.isPending && <Spinner />} Ngừng bán
          </button>
        </>}>
        <p>Gói sẽ không còn xuất hiện trong danh sách đăng ký mới. Các đăng ký đã có vẫn được giữ nguyên.</p>
      </Dialog>

      <Dialog open={!!deleteTarget} onClose={() => setDeleteTarget(undefined)}
        title={'Xóa vĩnh viễn gói ' + (deleteTarget?.name ?? '') + '?'}
        actions={<>
          <button type="button" className="btn btn-ghost" onClick={() => setDeleteTarget(undefined)}>Huỷ</button>
          <button type="button" className="btn btn-danger" disabled={deletePlan.isPending}
            onClick={() => deleteTarget && deletePlan.mutate(deleteTarget)}>
            {deletePlan.isPending && <Spinner />} Xóa vĩnh viễn
          </button>
        </>}>
        <p>Gói sẽ bị xóa khỏi hệ thống và không thể khôi phục. Gói đã có đăng ký hội viên sẽ không được xóa để giữ lịch sử.</p>
      </Dialog>
    </main>
  );
}

function PlanFormDialog({ open, editing, saving, onClose, onSave }: {
  open: boolean;
  editing?: Plan;
  saving: boolean;
  onClose: () => void;
  onSave: (form: PlanForm) => void;
}) {
  const [form, setForm] = useState<PlanForm>(() => formFromPlan(editing));
  const [errors, setErrors] = useState<PlanErrors>({});
  const set = (key: keyof PlanForm, value: string) => setForm((current) => ({ ...current, [key]: value }));
  const original = formFromPlan(editing);
  const termsChanged = form.price !== original.price
    || form.durationDays !== original.durationDays
    || form.maxClasses !== original.maxClasses;

  const submit = (event: FormEvent) => {
    event.preventDefault();
    const next: PlanErrors = {};
    if (!editing && !CODE_RE.test(form.code.trim())) next.code = 'Mã gói chỉ gồm chữ không dấu, số, “-”, “_” và tối đa 30 ký tự.';
    if (!form.name.trim()) next.name = 'Nhập tên gói.';
    else if (form.name.trim().length > 120) next.name = 'Tên gói tối đa 120 ký tự.';
    if (form.description.length > 500) next.description = 'Mô tả tối đa 500 ký tự.';
    const lines = benefitLines(form.benefits);
    if (lines.length > MAX_BENEFITS) next.benefits = `Tối đa ${MAX_BENEFITS} quyền lợi (đang có ${lines.length}).`;
    else if (lines.some((l) => l.length > MAX_BENEFIT_LENGTH)) next.benefits = `Mỗi quyền lợi tối đa ${MAX_BENEFIT_LENGTH} ký tự.`;
    const duration = Number(form.durationDays);
    if (!Number.isInteger(duration) || duration < 1 || duration > 3650) next.durationDays = 'Thời hạn từ 1 đến 3650 ngày.';
    const price = Number(form.price);
    if (form.price === '' || !Number.isFinite(price) || price < 0 || price > 99_999_999) next.price = 'Mức phí từ 0 đến 99.999.999đ.';
    if (form.maxClasses !== '') {
      const maxClasses = Number(form.maxClasses);
      if (!Number.isInteger(maxClasses) || maxClasses < 1 || maxClasses > 10_000) next.maxClasses = 'Số buổi từ 1 đến 10.000; để trống nếu không giới hạn.';
    }
    setErrors(next);
    if (Object.keys(next).length === 0) onSave(form);
  };

  return (
    <Dialog open={open} onClose={onClose}
      title={editing ? 'Sửa gói ' + editing.name : 'Tạo gói thành viên'}
      wide
      actions={<>
        <button type="button" className="btn btn-ghost" onClick={onClose}>Huỷ</button>
        <button type="submit" form="membership-plan-form" className="btn btn-primary" disabled={saving}>
          {saving && <Spinner />} {editing ? 'Lưu thay đổi' : 'Tạo gói'}
        </button>
      </>}>
      <form id="membership-plan-form" className="form-grid" onSubmit={submit} noValidate>
        <div className="field">
          <label className="label" htmlFor="mp-code">Mã gói *</label>
          <input id="mp-code" className="input" maxLength={30} disabled={!!editing} value={form.code}
            onChange={(event) => set('code', event.target.value.toUpperCase())} />
          {errors.code && <span className="field-error">{errors.code}</span>}
          {editing && <span className="hint">Mã gói không thể thay đổi sau khi tạo.</span>}
        </div>
        <div className="field">
          <label className="label" htmlFor="mp-name">Tên gói *</label>
          <input id="mp-name" className="input" maxLength={120} autoFocus value={form.name}
            onChange={(event) => set('name', event.target.value)} />
          {errors.name && <span className="field-error">{errors.name}</span>}
        </div>
        <div className="field">
          <label className="label" htmlFor="mp-price">Mức phí (VNĐ) *</label>
          <input id="mp-price" className="input" type="number" min={0} max={99_999_999} step={1000}
            value={form.price} onChange={(event) => set('price', event.target.value)} />
          {errors.price && <span className="field-error">{errors.price}</span>}
        </div>
        <div className="field">
          <label className="label" htmlFor="mp-days">Thời hạn (ngày) *</label>
          <input id="mp-days" className="input" type="number" min={1} max={3650} step={1}
            value={form.durationDays} onChange={(event) => set('durationDays', event.target.value)} />
          {errors.durationDays && <span className="field-error">{errors.durationDays}</span>}
        </div>
        <div className="field">
          <label className="label" htmlFor="mp-classes">Số buổi được dùng</label>
          <input id="mp-classes" className="input" type="number" min={1} max={10000} step={1}
            placeholder="Không giới hạn" value={form.maxClasses} onChange={(event) => set('maxClasses', event.target.value)} />
          {errors.maxClasses && <span className="field-error">{errors.maxClasses}</span>}
          <span className="hint">Để trống nếu gói không giới hạn số buổi.</span>
        </div>
        {editing && termsChanged && (
          <div className="alert alert-warn" role="status" style={{ gridColumn: '1 / -1' }}>
            <span>
              Mức phí, thời hạn và số buổi mới chỉ áp dụng cho <strong>đơn tạo sau khi lưu</strong>.
              Gói hội viên đã mua, đơn đang chờ thanh toán và doanh thu đã ghi nhận vẫn giữ theo điều kiện cũ.
            </span>
          </div>
        )}
        <div className="field" style={{ gridColumn: '1 / -1' }}>
          <label className="label" htmlFor="mp-description">Mô tả</label>
          <textarea id="mp-description" className="input textarea" maxLength={500} value={form.description}
            onChange={(event) => set('description', event.target.value)} />
          {errors.description && <span className="field-error">{errors.description}</span>}
        </div>
        <div className="field" style={{ gridColumn: '1 / -1' }}>
          <label className="label" htmlFor="mp-benefits">Quyền lợi hiển thị cho hội viên</label>
          <textarea id="mp-benefits" className="input textarea" rows={4} value={form.benefits}
            placeholder={'Mỗi dòng một quyền lợi, ví dụ:\nTham gia tất cả bộ môn của trung tâm\nKhăn tập miễn phí mỗi buổi'}
            aria-describedby="mp-benefits-hint" onChange={(event) => set('benefits', event.target.value)} />
          {errors.benefits && <span className="field-error">{errors.benefits}</span>}
          <span id="mp-benefits-hint" className="hint">
            Mỗi dòng một quyền lợi, tối đa {MAX_BENEFITS} dòng. Chỉ ghi những gì trung tâm thực sự cung cấp.
            Để trống thì thẻ gói sẽ hiện phần Mô tả.
          </span>
        </div>
      </form>
    </Dialog>
  );
}