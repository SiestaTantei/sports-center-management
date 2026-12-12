import { useRef, useState, type FormEvent } from 'react';
import { Link } from 'react-router-dom';
import { useMutation, useQuery } from '@tanstack/react-query';
import { ArrowRight, Clock, CreditCard, LayoutGrid, Send } from 'lucide-react';
import { aiApi, membershipApi } from '../../api/endpoints';
import { errorMessage } from '../../api/client';
import type { AiAssistantResponse } from '../../api/types';
import { dmy, hm } from '../../lib/format';
import { ErrorBox, Spinner } from '../../components/ui';
import { EmptyState, PageHeader, SectionHead, StatCard } from '../../components/kit';

type Message = { role: 'user' | 'ai'; text: string; intent?: string; grounding?: unknown };

const INTENT_LABEL: Record<string, [string, string]> = {
  MEMBERSHIP: ['Gói tập', 'info'],
  SCHEDULE: ['Lịch tập', 'info'],
  WORKOUT: ['Bài tập', 'info'],
  CENTER: ['Trung tâm', 'neutral'],
  ESCALATE: ['Nâng cấp nhân viên', 'warn'],
  UNKNOWN: ['Chưa rõ ý định', 'neutral'],
};

export default function MemberAiAssistant() {
  const inputRef = useRef<HTMLInputElement>(null);
  const [messages, setMessages] = useState<Message[]>([]);
  const [input, setInput] = useState('');
  const [loading, setLoading] = useState(false);

  const sub = useQuery({ queryKey: ['my-subscription'], queryFn: membershipApi.mySubscription, retry: false });

  const ask = useMutation({
    mutationFn: (message: string) => aiApi.ask(message),
    onSuccess: (r: AiAssistantResponse) => {
      setMessages((ms) => [...ms, { role: 'ai', text: r.answer, intent: r.intent, grounding: r.groundingData }]);
      setLoading(false);
      inputRef.current?.focus();
    },
    onError: (e) => {
      setMessages((ms) => [...ms, { role: 'ai', text: errorMessage(e), intent: 'ERROR' }]);
      setLoading(false);
    },
  });

  const submit = (e: FormEvent) => {
    e.preventDefault();
    const m = input.trim();
    if (!m || loading) return;
    setMessages((ms) => [...ms, { role: 'user', text: m }]);
    setInput('');
    setLoading(true);
    ask.mutate(m);
  };

  return (
    <main className="page">
      <PageHeader title="Trợ lý AI"
        description="Hỏi tôi về gói tập, lịch tập sắp tới, bài tập hoặc dịch vụ của trung tâm." />

      {sub.isError ? <ErrorBox error={sub.error} onRetry={() => sub.refetch()} /> : (
        <>
          <section className="card stack" style={{ ['--gap' as string]: '12px', marginBottom: 14 }}>
            <SectionHead title="Gói tập của bạn" />
            {sub.data ? (
              <div className="stat-grid">
                <StatCard icon={CreditCard} label="Gói hiện tại" value={sub.data.planName} />
                <StatCard icon={LayoutGrid} label="Hạn sử dụng" value={dmy(sub.data.endDate)}
                  hint={sub.data.remainingClasses == null ? 'Không giới hạn buổi' : `Còn ${sub.data.remainingClasses} lượt`} />
                <StatCard icon={Clock} tone={sub.data.status === 'ACTIVE' ? 'success' : 'warn'}
                  label="Trạng thái" value={sub.data.status === 'ACTIVE' ? 'Đang hoạt động' : sub.data.status} />
              </div>
            ) : <EmptyState compact icon={CreditCard} title="Chưa có gói tập" text="Hãy chọn gói trên trang Gói tập." />}
          </section>

          <section className="card stack" style={{ ['--gap' as string]: '10px' }}>
            <SectionHead title="Trò chuyện với AI" />
            <div className="stack" style={{ ['--gap' as string]: '10px', maxHeight: 420, overflowY: 'auto' }}>
              {messages.length === 0 ? (
                <p className="small muted">Chào bạn, tôi là trợ lý AI của Nexus Sports. Bạn muốn hỏi điều gì?</p>
              ) : messages.map((m, i) => (
                <Bubble key={i} m={m} />
              ))}
              {loading && <p className="small muted" style={{ display: 'flex', alignItems: 'center', gap: 6 }}>
                <Spinner label="AI đang trả lời" /> Đang trả lời…
              </p>}
            </div>
            <form onSubmit={submit} style={{ display: 'flex', gap: 8, marginTop: 10 }}>
              <input ref={inputRef} className="input" value={input} onChange={(e) => setInput(e.target.value)}
                placeholder="Hỏi về gói tập, lịch tập, bài tập…" disabled={loading} autoComplete="off" style={{ flex: 1 }} />
              <button type="submit" className="btn btn-primary" disabled={loading || !input.trim()}>
                {loading ? <Spinner label="Đang gửi" /> : <Send size={16} aria-hidden="true" />} Gửi
              </button>
            </form>
          </section>
        </>
      )}
    </main>
  );
}

function Bubble({ m }: { m: Message }) {
  const isUser = m.role === 'user';
  const label = m.intent ? INTENT_LABEL[m.intent] : undefined;
  return (
    <div className={`stack`} style={{ ['--gap' as string]: '4px', alignItems: isUser ? 'flex-end' : 'flex-start' }}>
      <span className="small muted">{isUser ? 'Bạn' : 'Trợ lý AI'}</span>
      <article className={`card`} style={{ maxWidth: '85%', margin: 0 }}>
        <p className="msg-text" style={{ margin: 0, whiteSpace: 'pre-wrap' }}>{m.text}</p>
        {label && <span className={`badge badge-${label[1]}`} style={{ marginTop: 8 }} title={m.intent}>{label[0]}</span>}
        {!isUser && m.grounding != null && <Grounding data={m.grounding} />}
        {!isUser && m.intent === 'ESCALATE' && (
          <Link to="/app/notifications" className="btn btn-sm btn-secondary" style={{ marginTop: 8 }}>
            <ArrowRight size={14} aria-hidden="true" style={{ verticalAlign: -2 }} /> Xem thông báo / liên hệ nhân viên
          </Link>
        )}
      </article>
    </div>
  );
}

function Grounding({ data }: { data: unknown }) {
  if (!data || typeof data !== 'object') return null;
  const d = data as Record<string, unknown>;
  if (typeof d.PlanName === 'string') {
    const rem = d.RemainingClasses == null ? 'không giới hạn buổi' : `còn ${d.RemainingClasses} lượt`;
    return (
      <p className="small" style={{ margin: '8px 0 0', borderTop: '1px solid var(--border)', paddingTop: 8 }}>
        <strong>{d.PlanName as string}</strong>{d.PlanCode ? ` (mã ${d.PlanCode as string})` : ''}
        {d.StartDate ? ` • ${dmy(d.StartDate as string)}` : ''}{d.EndDate ? ` – ${dmy(d.EndDate as string)}` : ''} • {rem}
      </p>
    );
  }
  if (Array.isArray(d.Items)) {
    const items = d.Items as Array<Record<string, unknown>>;
    return (
      <div className="small" style={{ margin: '8px 0 0', borderTop: '1px solid var(--border)', paddingTop: 8 }}>
        <span className="muted">Buổi tập sắp tới:</span>
        <ul style={{ margin: '4px 0 0', paddingLeft: 18 }}>
          {items.map((it, i) => (
            <li key={i}>
              {String(it.ClassName ?? 'Lớp tập')} — {it.StartTime ? hm(String(it.StartTime)) : ''}
              {it.Room ? `, phòng ${it.Room}` : ''}{it.Coach ? `, HLV ${it.Coach}` : ''}
            </li>
          ))}
        </ul>
      </div>
    );
  }
  return null;
}
