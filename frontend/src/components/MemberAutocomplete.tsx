import { useEffect, useMemo, useState, type KeyboardEvent, type RefObject } from 'react';
import { useQuery } from '@tanstack/react-query';
import { Search, UserRound } from 'lucide-react';
import { usersApi } from '../api/endpoints';
import type { UserResponse } from '../api/types';
import { initials } from '../lib/format';
import { Empty, ErrorBox, SkeletonRows, useDebounced } from './ui';

export function MemberAutocomplete({
  onPick,
  onSubmitRaw,
  inputRef,
  placeholder = 'Gõ tên, SĐT, email hoặc mã hội viên (VD: MEM…)',
  autoFocus = false,
}: {
  onPick: (u: UserResponse) => void;
  onSubmitRaw?: (raw: string) => void;
  inputRef?: RefObject<HTMLInputElement>;
  placeholder?: string;
  autoFocus?: boolean;
}) {
  const [text, setText] = useState('');
  const [idx, setIdx] = useState(0);
  const kw = useDebounced(text.trim(), 220);
  const q = useQuery({
    queryKey: ['member-search', kw],
    queryFn: () => usersApi.searchMembers(kw),
    enabled: kw.length >= 2,
  });
  const items = useMemo(() => q.data?.items ?? [], [q.data]);
  useEffect(() => setIdx(0), [kw]);

  const onKey = (e: KeyboardEvent<HTMLInputElement>) => {
    if (e.key === 'ArrowDown' && items.length) { e.preventDefault(); setIdx((i) => Math.min(items.length - 1, i + 1)); }
    if (e.key === 'ArrowUp' && items.length) { e.preventDefault(); setIdx((i) => Math.max(0, i - 1)); }
    if (e.key === 'Enter') {
      const trimmed = text.trim();
      if (items.length && kw === trimmed) {
        e.preventDefault();
        onPick(items[idx]);
        setText('');
      } else if (onSubmitRaw && trimmed.length >= 2) {
        e.preventDefault();
        onSubmitRaw(trimmed);
        setText('');
      }
    }
  };

  return (
    <div className="stack" style={{ ['--gap' as string]: '8px' }}>
      <div style={{ position: 'relative' }}>
        <Search size={18} aria-hidden="true" style={{ position: 'absolute', left: 14, top: 14, color: 'var(--muted)' }} />
        <input
          ref={inputRef}
          className="input"
          autoFocus={autoFocus}
          role="combobox"
          aria-expanded={items.length > 0}
          placeholder={placeholder}
          value={text}
          onChange={(e) => setText(e.target.value)}
          onKeyDown={onKey}
          style={{ paddingLeft: 42 }}
        />
      </div>
      {kw.length >= 2 && (
        <div role="listbox" aria-label="Kết quả tìm hội viên" style={{ border: '1px solid var(--line)', borderRadius: 12, overflow: 'hidden', background: '#fff' }}>
          {q.isLoading ? <div style={{ padding: 12 }}><SkeletonRows rows={2} /></div>
            : q.isError ? <div style={{ padding: 12 }}><ErrorBox error={q.error} /></div>
            : !items.length ? (
              <Empty title="Không tìm thấy hội viên" icon={<UserRound size={28} aria-hidden="true" />}>
                <span className="small">Kiểm tra lại mã HV/SĐT hoặc đăng ký hội viên mới tại mục Hội viên.</span>
              </Empty>
            ) : items.map((u, i) => (
              <div
                key={u.userId}
                role="option"
                aria-selected={i === idx}
                onMouseEnter={() => setIdx(i)}
                onClick={() => { onPick(u); setText(''); }}
                className="row"
                style={{
                  padding: '10px 14px',
                  cursor: 'pointer',
                  background: i === idx ? 'var(--primary-soft)' : undefined,
                  ['--gap' as string]: '12px',
                  flexWrap: 'nowrap',
                }}
              >
                <span className="avatar avatar-soft" style={{ width: 32, height: 32, fontSize: 12 }}>{initials(u.fullName)}</span>
                <div style={{ flex: 1, minWidth: 0 }}>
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
