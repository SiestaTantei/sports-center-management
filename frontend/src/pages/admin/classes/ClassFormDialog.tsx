import { useEffect, useMemo, useState, type FormEvent } from 'react';
import { useMutation } from '@tanstack/react-query';
import { catalogApi } from '../../../api/endpoints';
import { errorMessage } from '../../../api/client';
import type { ClassItem, ClassLevel, ClassUpsertRequest, Room } from '../../../api/types';
import { levelLabel } from '../../../lib/format';
import { suggestClassCode } from '../../../lib/scheduling';
import { Dialog, Spinner, useToast } from '../../../components/ui';
import { QuickAddRoom } from './QuickAddRoom';
import { coachOptionLabel, useCatalogRefs, useInvalidateSchedule, useRankedCoaches } from './shared';

const LEVELS: ClassLevel[] = ['ALL', 'BEGINNER', 'INTERMEDIATE', 'ADVANCED'];
const DURATIONS = [45, 60, 90, 120];

type Form = {
  name: string; code: string; sportId: string; coachId: string; roomId: string;
  level: ClassLevel; capacity: string; duration: string; description: string;
  status: 'ACTIVE' | 'INACTIVE';
};

const fromClass = (c?: ClassItem): Form => ({
  name: c?.name ?? '',
  code: c?.code ?? '',
  sportId: c ? String(c.sportId) : '',
  coachId: c?.defaultCoachId ? String(c.defaultCoachId) : '',
  roomId: c?.defaultRoomId ? String(c.defaultRoomId) : '',
  level: c?.level ?? 'ALL',
  capacity: c ? String(c.defaultCapacity) : '',
  duration: c ? String(c.durationMinutes) : '60',
  description: c?.description ?? '',
  status: c?.status ?? 'ACTIVE',
});

/**
 * Tạo / sửa lớp. Giảm thao tác:
 *  - Mã lớp tự gợi ý từ bộ môn + tên (sửa tay thì thôi gợi ý).
 *  - HLV đúng chuyên môn bộ môn được đưa lên đầu, tự chọn nếu chỉ có 1 người phù hợp.
 *  - Chọn phòng ⇒ sức chứa tự điền / tự giới hạn theo phòng.
 *  - "Tạo & xếp lịch" mở luôn hộp xếp lịch cho lớp mới.
 */
export function ClassFormDialog({ open, editing, onClose, onSaved }: {
  open: boolean;
  editing?: ClassItem;
  onClose: () => void;
  onSaved: (cls: ClassItem, scheduleNow: boolean) => void;
}) {
  const toast = useToast();
  const invalidate = useInvalidateSchedule();
  const refs = useCatalogRefs();
  const [f, setF] = useState<Form>(() => fromClass(editing));
  const [codeTouched, setCodeTouched] = useState(false);
  const isEdit = !!editing;

  // Chỉ nạp lại khi mở hộp thoại / đổi lớp — không reset khi danh sách lớp refetch.
  useEffect(() => {
    if (open) { setF(fromClass(editing)); setCodeTouched(!!editing); }
  }, [open, editing?.classId]); // eslint-disable-line react-hooks/exhaustive-deps

  const set = <K extends keyof Form>(k: K, v: Form[K]) => setF((x) => ({ ...x, [k]: v }));
  const sport = refs.sports.find((s) => String(s.sportId) === f.sportId);
  const room = refs.rooms.find((r) => String(r.roomId) === f.roomId);
  const ranked = useRankedCoaches(refs.coaches, sport);

  // Gợi ý mã lớp khi chưa sửa tay.
  useEffect(() => {
    if (!codeTouched && !isEdit) set('code', suggestClassCode(sport?.code, f.name));
  }, [f.name, sport?.code, codeTouched, isEdit]);

  // Đổi bộ môn: nếu chỉ có đúng 1 HLV phù hợp và chưa chọn ai ⇒ chọn luôn.
  useEffect(() => {
    if (!sport || f.coachId) return;
    const matches = ranked.filter((r) => r.match);
    if (matches.length === 1) set('coachId', String(matches[0].coach.userId));
  }, [sport?.sportId]); // eslint-disable-line react-hooks/exhaustive-deps

  const pickRoom = (roomId: string, created?: Room) => {
    const r = created ?? refs.rooms.find((x) => String(x.roomId) === roomId);
    setF((x) => {
      const cap = Number(x.capacity);
      const capacity = !r ? x.capacity : !x.capacity || cap > r.capacity ? String(r.capacity) : x.capacity;
      return { ...x, roomId, capacity };
    });
  };

  const capacity = Number(f.capacity);
  const duration = Number(f.duration);
  const errors = useMemo(() => ({
    name: f.name.trim().length < 2 ? 'Nhập tên lớp.' : '',
    code: !isEdit && !/^[A-Za-z0-9_-]{1,30}$/.test(f.code) ? 'Chỉ gồm chữ không dấu, số, "-" hoặc "_" (tối đa 30).' : '',
    sport: !f.sportId ? 'Chọn bộ môn.' : '',
    capacity: !Number.isInteger(capacity) || capacity < 1 || capacity > 500 ? 'Từ 1 đến 500.'
      : room && capacity > room.capacity ? `Phòng ${room.name} chỉ chứa ${room.capacity}.` : '',
    duration: !Number.isInteger(duration) || duration < 1 || duration > 300 ? 'Từ 1 đến 300 phút.' : '',
  }), [f, capacity, duration, room, isEdit]);
  const valid = Object.values(errors).every((e) => !e);

  const m = useMutation({
    mutationFn: (_scheduleAfter: boolean) => {
      const body: ClassUpsertRequest = {
        sportId: Number(f.sportId),
        name: f.name.trim(),
        level: f.level,
        defaultCapacity: capacity,
        durationMinutes: duration,
        description: f.description.trim() || null,
      };
      if (isEdit) {
        return catalogApi.updateClass(editing!.classId, {
          ...body,
          defaultCoachId: f.coachId ? Number(f.coachId) : 0,
          defaultRoomId: f.roomId ? Number(f.roomId) : 0,
          status: f.status,
        });
      }
      return catalogApi.createClass({
        ...body,
        code: f.code.trim().toUpperCase(),
        defaultCoachId: f.coachId ? Number(f.coachId) : null,
        defaultRoomId: f.roomId ? Number(f.roomId) : null,
      });
    },
    onSuccess: (cls, scheduleAfter) => {
      toast(isEdit ? `Đã lưu lớp ${cls.name}.` : `Đã tạo lớp ${cls.name}.`);
      invalidate();
      onSaved(cls, scheduleAfter);
    },
    onError: (e) => toast(errorMessage(e), 'error'),
  });

  const submit = (after: boolean) => (e?: FormEvent) => {
    e?.preventDefault();
    if (!valid || m.isPending) return;
    m.mutate(after);
  };

  return (
    <Dialog open={open} onClose={onClose} wide title={isEdit ? `Sửa lớp ${editing!.code}` : 'Tạo lớp mới'}
      actions={<>
        <button type="button" className="btn btn-ghost" onClick={onClose}>Huỷ</button>
        {!isEdit && (
          <button type="button" className="btn btn-outline" disabled={!valid || m.isPending} onClick={() => submit(false)()}>
            Chỉ tạo lớp
          </button>
        )}
        <button type="submit" form="class-form" className="btn btn-primary" disabled={!valid || m.isPending}>
          {m.isPending && <Spinner />} {isEdit ? 'Lưu thay đổi' : 'Tạo & xếp lịch ngay'}
        </button>
      </>}>
      <form id="class-form" className="form-grid" onSubmit={submit(!isEdit)}>
        <div className="field" style={{ gridColumn: '1 / -1' }}>
          <label className="label" htmlFor="cf-name">Tên lớp *</label>
          <input id="cf-name" className="input" autoFocus value={f.name} onChange={(e) => set('name', e.target.value)}
            placeholder="VD: Yoga sáng cơ bản" />
        </div>

        <div className="field">
          <label className="label" htmlFor="cf-sport">Bộ môn *</label>
          <select id="cf-sport" className="select" value={f.sportId} onChange={(e) => set('sportId', e.target.value)}>
            <option value="">— Chọn bộ môn —</option>
            {refs.sports.map((s) => <option key={s.sportId} value={s.sportId}>{s.name}</option>)}
          </select>
        </div>

        <div className="field">
          <label className="label" htmlFor="cf-code">Mã lớp *</label>
          <input id="cf-code" className="input" value={f.code} disabled={isEdit}
            onChange={(e) => { setCodeTouched(true); set('code', e.target.value.toUpperCase()); }} />
          {errors.code && f.code ? <span className="field-error">{errors.code}</span>
            : !isEdit && <span className="hint">Tự gợi ý theo bộ môn và tên — có thể sửa.</span>}
        </div>

        <div className="field" style={{ gridColumn: '1 / -1' }}>
          <span className="label" id="cf-level">Trình độ</span>
          <div className="segmented" role="group" aria-labelledby="cf-level">
            {LEVELS.map((l) => (
              <button key={l} type="button" aria-pressed={f.level === l} onClick={() => set('level', l)}>{levelLabel[l]}</button>
            ))}
          </div>
        </div>

        <div className="field">
          <label className="label" htmlFor="cf-coach">HLV mặc định</label>
          <select id="cf-coach" className="select" value={f.coachId} onChange={(e) => set('coachId', e.target.value)}>
            <option value="">— Chưa phân công —</option>
            {ranked.map((r) => <option key={r.coach.userId} value={r.coach.userId}>{coachOptionLabel(r)}</option>)}
          </select>
          <span className="hint">
            {sport && !ranked.some((r) => r.match) ? `Chưa có HLV nào ghi chuyên môn ${sport.name}.` : 'HLV đúng chuyên môn được xếp lên đầu.'}
          </span>
        </div>

        <div className="field">
          <label className="label" htmlFor="cf-room">Phòng mặc định</label>
          <select id="cf-room" className="select" value={f.roomId} onChange={(e) => pickRoom(e.target.value)}>
            <option value="">— Chưa chọn —</option>
            {refs.rooms.map((r) => <option key={r.roomId} value={r.roomId}>{r.name} · {r.capacity} chỗ</option>)}
          </select>
          <QuickAddRoom defaultCapacity={capacity > 0 ? capacity : undefined}
            onCreated={(r) => pickRoom(String(r.roomId), r)} />
        </div>

        <div className="field">
          <label className="label" htmlFor="cf-cap">Sức chứa *</label>
          <input id="cf-cap" className="input" type="number" min={1} max={room?.capacity ?? 500} value={f.capacity}
            onChange={(e) => set('capacity', e.target.value)} />
          {errors.capacity && f.capacity ? <span className="field-error">{errors.capacity}</span>
            : <span className="hint">{room ? `Tối đa ${room.capacity} theo phòng.` : 'Chọn phòng để tự điền.'}</span>}
        </div>

        <div className="field">
          <span className="label" id="cf-dur">Thời lượng mỗi buổi *</span>
          <div className="row" style={{ ['--gap' as string]: '8px', flexWrap: 'nowrap' }} role="group" aria-labelledby="cf-dur">
            {DURATIONS.map((d) => (
              <button key={d} type="button" className="chip" aria-pressed={duration === d} onClick={() => set('duration', String(d))}>{d}′</button>
            ))}
            <label htmlFor="cf-dur-custom" className="sr-only">Số phút khác</label>
            <input id="cf-dur-custom" className="input" type="number" min={1} max={300} style={{ width: 84 }}
              value={f.duration} onChange={(e) => set('duration', e.target.value)} />
          </div>
          {errors.duration && <span className="field-error">{errors.duration}</span>}
        </div>

        {isEdit && (
          <div className="field" style={{ gridColumn: '1 / -1' }}>
            <span className="label">Lịch cố định</span>
            <span>{editing!.schedulePattern ?? 'Chưa xếp lịch'}</span>
            <span className="hint">Tự cập nhật theo các buổi đã xếp — muốn đổi lịch, dùng “Xếp lịch học”.</span>
          </div>
        )}

        <div className="field" style={{ gridColumn: '1 / -1' }}>
          <label className="label" htmlFor="cf-desc">Mô tả</label>
          <textarea id="cf-desc" className="input textarea" maxLength={1000} value={f.description}
            onChange={(e) => set('description', e.target.value)} />
        </div>

        {isEdit && (
          <div className="field" style={{ gridColumn: '1 / -1' }}>
            <span className="label" id="cf-status">Trạng thái</span>
            <div className="segmented" role="group" aria-labelledby="cf-status">
              <button type="button" aria-pressed={f.status === 'ACTIVE'} onClick={() => set('status', 'ACTIVE')}>Đang mở</button>
              <button type="button" aria-pressed={f.status === 'INACTIVE'} onClick={() => set('status', 'INACTIVE')}>Tạm dừng</button>
            </div>
            {f.status === 'INACTIVE' && editing?.status === 'ACTIVE' && (
              <span className="hint">Lớp tạm dừng sẽ không xếp thêm buổi mới; các buổi đã xếp vẫn giữ nguyên.</span>
            )}
          </div>
        )}
      </form>
    </Dialog>
  );
}
