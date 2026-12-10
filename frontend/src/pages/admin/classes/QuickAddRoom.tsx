import { useState, type KeyboardEvent } from 'react';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { Plus } from 'lucide-react';
import { catalogApi } from '../../../api/endpoints';
import { errorMessage } from '../../../api/client';
import type { Room } from '../../../api/types';
import { fold } from '../../../lib/scheduling';
import { Spinner, useToast } from '../../../components/ui';

/** "Studio Yoga Ánh Dương" → "STUDIO-YOGA-AD" (theo kiểu mã phòng mẫu như STUDIO-A, RING-C). */
export function suggestRoomCode(name: string) {
  const words = fold(name).split(/[^a-z0-9]+/).filter(Boolean);
  if (!words.length) return '';
  const head = words.slice(0, 2).join('-');
  const tail = words.slice(2).map((w) => (/^\d+$/.test(w) ? w : w[0])).join('');
  return [head, tail].filter(Boolean).join('-').toUpperCase().slice(0, 30);
}

/**
 * Thêm nhanh phòng tập ngay trong form lớp (quản lý) — không phải rời form.
 * Nằm trong <form> lớp nên không dùng <form> lồng: Enter được chặn và xử lý tại đây.
 */
export function QuickAddRoom({ defaultCapacity, onCreated }: {
  defaultCapacity?: number;
  onCreated: (room: Room) => void;
}) {
  const toast = useToast();
  const qc = useQueryClient();
  const [open, setOpen] = useState(false);
  const [name, setName] = useState('');
  const [code, setCode] = useState('');
  const [codeTouched, setCodeTouched] = useState(false);
  const [capacity, setCapacity] = useState('');
  const [location, setLocation] = useState('');

  const effectiveCode = codeTouched ? code : suggestRoomCode(name);
  const cap = Number(capacity);
  const errors = {
    name: name.trim().length < 2 ? 'Nhập tên phòng.' : '',
    code: !/^[A-Za-z0-9_-]{1,30}$/.test(effectiveCode) ? 'Chỉ gồm chữ không dấu, số, "-" hoặc "_".' : '',
    capacity: !Number.isInteger(cap) || cap < 1 || cap > 500 ? 'Từ 1 đến 500.' : '',
  };
  const valid = !errors.name && !errors.code && !errors.capacity;

  const reset = () => {
    setName(''); setCode(''); setCodeTouched(false); setLocation('');
    setCapacity(defaultCapacity ? String(defaultCapacity) : '');
  };
  const show = () => { reset(); setOpen(true); };

  const m = useMutation({
    mutationFn: () => catalogApi.createRoom({
      code: effectiveCode.toUpperCase(),
      name: name.trim(),
      capacity: cap,
      location: location.trim() || null,
    }),
    onSuccess: (room) => {
      qc.setQueryData<Room[]>(['rooms', 'ACTIVE'], (xs) => [...(xs ?? []), room]);
      qc.invalidateQueries({ queryKey: ['rooms'] });
      toast(`Đã thêm phòng ${room.name}.`);
      setOpen(false);
      onCreated(room);
    },
    onError: (e) => toast(errorMessage(e), 'error'),
  });

  const save = () => { if (valid && !m.isPending) m.mutate(); };
  const onKey = (e: KeyboardEvent) => {
    if (e.key === 'Enter') { e.preventDefault(); save(); }
    if (e.key === 'Escape') { e.preventDefault(); e.stopPropagation(); setOpen(false); }
  };

  if (!open) {
    return (
      <button type="button" className="btn btn-text btn-sm" style={{ alignSelf: 'flex-start', paddingLeft: 0 }} onClick={show}>
        <Plus size={14} aria-hidden /> Thêm phòng mới
      </button>
    );
  }

  return (
    <div role="group" aria-label="Thêm phòng mới" onKeyDown={onKey}
      style={{ border: '1px dashed var(--input-border)', borderRadius: 'var(--radius-md)', padding: 12,
        background: 'var(--surface-2)', display: 'grid', gap: 10, gridTemplateColumns: '1fr 1fr' }}>
      <div className="field" style={{ gridColumn: '1 / -1' }}>
        <label className="label" htmlFor="qr-name">Tên phòng *</label>
        <input id="qr-name" className="input" autoFocus value={name} onChange={(e) => setName(e.target.value)}
          placeholder="VD: Studio Yoga 2" />
        {errors.name && name && <span className="field-error">{errors.name}</span>}
      </div>
      <div className="field">
        <label className="label" htmlFor="qr-code">Mã phòng *</label>
        <input id="qr-code" className="input" value={effectiveCode}
          onChange={(e) => { setCodeTouched(true); setCode(e.target.value); }} />
        {errors.code && effectiveCode
          ? <span className="field-error">{errors.code}</span>
          : !codeTouched && <span className="hint">Tự gợi ý theo tên.</span>}
      </div>
      <div className="field">
        <label className="label" htmlFor="qr-cap">Sức chứa *</label>
        <input id="qr-cap" className="input" type="number" min={1} max={500} value={capacity}
          onChange={(e) => setCapacity(e.target.value)} />
        {errors.capacity && capacity && <span className="field-error">{errors.capacity}</span>}
      </div>
      <div className="field" style={{ gridColumn: '1 / -1' }}>
        <label className="label" htmlFor="qr-loc">Vị trí</label>
        <input id="qr-loc" className="input" value={location} onChange={(e) => setLocation(e.target.value)}
          placeholder="VD: Tầng 2 - Khu Đông" />
      </div>
      <div className="row" style={{ gridColumn: '1 / -1', justifyContent: 'flex-end', ['--gap' as string]: '8px' }}>
        <button type="button" className="btn btn-ghost btn-sm" onClick={() => setOpen(false)}>Huỷ</button>
        <button type="button" className="btn btn-outline btn-sm" disabled={!valid || m.isPending} onClick={save}>
          {m.isPending && <Spinner />} Thêm & chọn phòng
        </button>
      </div>
    </div>
  );
}
