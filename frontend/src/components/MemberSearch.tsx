import { useEffect, useMemo, useState, type KeyboardEvent, type RefObject } from 'react';
import { useQuery } from '@tanstack/react-query';
import { Search, UserRound } from 'lucide-react';
import { usersApi } from '../api/endpoints';
import type { UserResponse } from '../api/types';
import { initials } from '../lib/format';
import { Empty, ErrorBox, SkeletonRows, useDebounced } from './ui';

/** Ô tìm hội viên: gõ tên/SĐT/email, ↑↓ để chọn, Enter để xác nhận. */
export function MemberSearch({ onPick, inputRef, labelledBy, autoFocus = true }: {
  onPick: (u: UserResponse) => void;
  inputRef?: RefObject<HTMLInputElement>;
  labelledBy: string;
  autoFocus?: boolean;
}) {
  const [text, setText] = useState('');
  const [idx, setIdx] = useState(0);
  const kw = useDebounced(text.trim(), 250);
  const q = useQuery({ queryKey: ['member-search', kw], queryFn: () => usersApi.searchMembers(kw), enabled: kw.length >= 2 });
  const items = useMemo(() => q.data?.items ?? [], [q.data]);
  useEffect(() => setIdx(0), [kw]);

  const onKey = (e: KeyboardEvent<HTMLInputElement>) => {
    if (!items.length) return;
    if (e.key === 'ArrowDown') { e.preventDefault(); setIdx((i) => Math.min(items.length - 1, i + 1)); }
    if (e.key === 'ArrowUp') { e.preventDefault(); setIdx((i) => Math.max(0, i - 1)); }
    if (e.key === 'Enter') { e.preventDefault(); onPick(items[idx]); }
  };

  return (
    <div className="stack" style={{ ['--gap' as string]: '8px' }}>
      <div style={{ position: 'relative' }}>
        <Search size={18} aria-hidden="true" style={{ position: 'absolute', left: 14, top: 14, color: 'var(--muted)' }} />
        <input ref={inputRef} className="input" autoFocus={autoFocus} aria-labelledby={labelledBy} role="combobox"
          aria-expanded={items.length > 0} aria-controls={`${labelledBy}-results`} aria-activedescendant={items[idx] ? `${labelledBy}-m-${items[idx].userId}` : undefined}
          placeholder="Gõ tên, số điện thoại, email hoặc mã hội viên (VD: MEM…)" value={text}
          onChange={(e) => setText(e.target.value)} onKeyDown={onKey} style={{ paddingLeft: 42 }} />
      </div>
      {kw.length >= 2 && (
        <div id={`${labelledBy}-results`} role="listbox" aria-label="Kết quả tìm hội viên" style={{ border: '1px solid var(--line)', borderRadius: 12, overflow: 'hidden' }}>
          {q.isLoading ? <div style={{ padding: 12 }}><SkeletonRows rows={2} /></div>
            : q.isError ? <div style={{ padding: 12 }}><ErrorBox error={q.error} /></div>
            : !items.length ? <Empty title="Không tìm thấy hội viên" icon={<UserRound size={30} aria-hidden="true" />}><span className="small">Kiểm tra lại mã HV/SĐT/email hoặc đăng ký hội viên mới.</span></Empty>
            : items.map((u, i) => (
              <div key={u.userId} id={`${labelledBy}-m-${u.userId}`} role="option" aria-selected={i === idx}
                onMouseEnter={() => setIdx(i)} onClick={() => onPick(u)}
                className="row" style={{ padding: '10px 14px', cursor: 'pointer', background: i === idx ? 'var(--primary-soft)' : undefined, ['--gap' as string]: '12px', flexWrap: 'nowrap' }}>
                <span className="avatar avatar-soft" style={{ width: 32, height: 32, fontSize: 12 }}>{initials(u.fullName)}</span>
                <div style={{ minWidth: 0 }}>
                  <div className="strong">
                    {u.fullName}
                    {u.memberProfile?.memberCode && (
                      <span className="mono muted small" style={{ marginLeft: 8 }}>#{u.memberProfile.memberCode}</span>
                    )}
                  </div>
                  <div className="small muted">{u.phone}{u.email ? ` · ${u.email}` : ''}</div>
                </div>
              </div>
            ))}
        </div>
      )}
    </div>
  );
}
