import { useEffect, useRef, useState, type FormEvent } from 'react';
import { useNavigate } from 'react-router-dom';
import { useMutation } from '@tanstack/react-query';
import { Bot, MessageCircle, Send, Sparkles, Trash2, X } from 'lucide-react';
import { aiApi, bookingsApi } from '../api/endpoints';
import { errorMessage } from '../api/client';
import type { AiAction, AiAssistantResponse } from '../api/types';
import { dmy, hm } from '../lib/format';
import { Spinner, useToast } from './ui';
import { useAuth } from '../auth/authStore';

type Message = { id: string; role: 'user' | 'ai'; text: string; intent?: string; grounding?: unknown; actions?: AiAction[] };

const SUGGESTIONS = ['Lịch tập hôm nay', 'Lớp có thể đăng ký tuần này', 'Gói tập của tôi', 'Gợi ý bài tập cho tôi'];

const INTENT_LABEL: Record<string, [string, string]> = {
  MEMBERSHIP: ['Gói tập', 'info'],
  SCHEDULE: ['Lịch tập', 'info'],
  AVAILABLE_CLASSES: ['Lớp đăng ký', 'info'],
  WORKOUT: ['Bài tập', 'info'],
  CENTER: ['Trung tâm', 'neutral'],
  ESCALATE: ['Chuyển nhân viên', 'warn'],
  UNKNOWN: ['Chưa rõ', 'neutral'],
};

const uid = () => Math.random().toString(36).slice(2) + Date.now().toString(36);

export default function SupportChatWidget() {
  const auth = useAuth();
  const userId = auth?.user.userId;
  const storeKey = `ai.chat.v${userId ?? 'guest'}`;
  const navigate = useNavigate();
  const toast = useToast();

  const [open, setOpen] = useState(false);
  const [booked, setBooked] = useState<Set<number>>(new Set());
  const [messages, setMessages] = useState<Message[]>([]);
  const [input, setInput] = useState('');
  const [loading, setLoading] = useState(false);
  const bodyRef = useRef<HTMLDivElement>(null);
  const inputRef = useRef<HTMLInputElement>(null);

  // Nạp lịch sử chat đã lưu (theo từng tài khoản) — thoát màn vào lại không mất.
  useEffect(() => {
    try {
      const raw = localStorage.getItem(storeKey);
      if (raw) setMessages(JSON.parse(raw) as Message[]);
      else setMessages([]);
    } catch { setMessages([]); }
  }, [storeKey]);

  // Lưu lịch sử mỗi khi có thay đổi.
  useEffect(() => {
    try { localStorage.setItem(storeKey, JSON.stringify(messages.slice(-100))); } catch { /* ignore quota */ }
  }, [messages, storeKey]);

  useEffect(() => {
    bodyRef.current?.scrollTo({ top: bodyRef.current.scrollHeight, behavior: 'smooth' });
  }, [messages, loading, open]);

  useEffect(() => {
    if (open) setTimeout(() => inputRef.current?.focus(), 100);
  }, [open]);

  const ask = useMutation({
    mutationFn: ({ message, history }: { message: string; history: { role: string; content: string }[] }) =>
      aiApi.ask(message, history),
    onSuccess: (r: AiAssistantResponse) => {
      setMessages((ms) => [...ms, { id: uid(), role: 'ai', text: r.answer, intent: r.intent, grounding: r.groundingData, actions: r.actions }]);
      setLoading(false);
    },
    onError: (e) => {
      setMessages((ms) => [...ms, { id: uid(), role: 'ai', text: errorMessage(e), intent: 'ERROR' }]);
      setLoading(false);
    },
  });

  const book = useMutation({
    mutationFn: (sessionId: number) => bookingsApi.create(sessionId),
    onSuccess: (_d, sessionId) => {
      setBooked((prev) => new Set(prev).add(sessionId));
      toast('Đã đăng ký lớp thành công!');
    },
    onError: (e) => toast(errorMessage(e), 'error'),
  });

  const onAction = (act: AiAction) => {
    if (act.kind === 'REGISTER_CLASS' && act.sessionId) {
      if (!booked.has(act.sessionId)) book.mutate(act.sessionId);
    } else if (act.url) {
      navigate(act.url);
    }
  };

  const send = (text: string) => {
    const m = text.trim();
    if (!m || loading) return;
    // Gửi kèm lịch sử hội thoại gần đây (6 lượt, cắt ngắn) để AI hiểu câu nối tiếp mà không phình prompt.
    const history = messages
      .slice(-6)
      .map((x) => ({ role: x.role === 'user' ? 'user' : 'ai', content: x.text.slice(0, 400) }));
    setMessages((ms) => [...ms, { id: uid(), role: 'user', text: m }]);
    setInput('');
    setLoading(true);
    ask.mutate({ message: m, history });
  };

  const submit = (e: FormEvent) => { e.preventDefault(); send(input); };

  const clear = () => {
    setMessages([]);
    try { localStorage.removeItem(storeKey); } catch { /* ignore */ }
  };

  if (!auth) return null;

  return (
    <>
      {!open && (
        <button type="button" className="ai-fab" aria-label="Mở trợ lý AI" onClick={() => setOpen(true)}>
          <MessageCircle size={26} aria-hidden="true" />
          <span className="ai-fab-dot" aria-hidden="true" />
        </button>
      )}

      {open && (
        <div className="ai-chat" role="dialog" aria-label="Trợ lý AI">
          <header className="ai-chat-head">
            <div className="ai-chat-title">
              <span className="ai-chat-avatar"><Bot size={18} aria-hidden="true" /></span>
              <div>
                <b>Trợ lý AI</b>
                <span className="ai-chat-sub">Nexus Sports · trực tuyến</span>
              </div>
            </div>
            <div className="ai-chat-actions">
              <button type="button" className="icon-btn" aria-label="Xóa lịch sử chat" title="Xóa lịch sử" onClick={clear}>
                <Trash2 size={17} aria-hidden="true" />
              </button>
              <button type="button" className="icon-btn" aria-label="Đóng" onClick={() => setOpen(false)}>
                <X size={18} aria-hidden="true" />
              </button>
            </div>
          </header>

          <div className="ai-chat-body" ref={bodyRef}>
            {messages.length === 0 && (
              <div className="ai-chat-empty">
                <Sparkles size={22} aria-hidden="true" />
                <p>Xin chào{auth.user.fullName ? ` ${auth.user.fullName.split(' ').slice(-1)[0]}` : ''}! Tôi là trợ lý AI của Nexus Sports. Bạn cần tư vấn gì?</p>
                <div className="ai-sug">
                  {SUGGESTIONS.map((s) => (
                    <button key={s} type="button" className="ai-sug-chip" onClick={() => send(s)}>{s}</button>
                  ))}
                </div>
              </div>
            )}

            {messages.map((m) => <Bubble key={m.id} m={m} onAction={onAction} booked={booked} />)}

            {loading && (
              <div className="ai-msg ai"><span className="ai-msg-role">Trợ lý AI</span>
                <div className="ai-bubble"><Spinner label="Đang trả lời" /> <span>Đang trả lời…</span></div>
              </div>
            )}
          </div>

          <form className="ai-chat-form" onSubmit={submit}>
            <input ref={inputRef} className="input" value={input} onChange={(e) => setInput(e.target.value)}
              placeholder="Hỏi về lịch tập, gói tập, bài tập…" disabled={loading} autoComplete="off" />
            <button type="submit" className="btn btn-primary" disabled={loading || !input.trim()} aria-label="Gửi">
              {loading ? <Spinner /> : <Send size={17} aria-hidden="true" />}
            </button>
          </form>
        </div>
      )}
    </>
  );
}

function Bubble({ m, onAction, booked }: { m: Message; onAction: (a: AiAction) => void; booked: Set<number> }) {
  const isUser = m.role === 'user';
  const label = m.intent ? INTENT_LABEL[m.intent] : undefined;
  const actions = !isUser ? (m.actions ?? []) : [];
  return (
    <div className={`ai-msg ${isUser ? 'user' : 'ai'}`}>
      <span className="ai-msg-role">{isUser ? 'Bạn' : 'Trợ lý AI'}</span>
      <div className="ai-bubble">
        <p className="ai-text">{m.text}</p>
        {label && <span className={`badge badge-${label[1]}`} title={m.intent}>{label[0]}</span>}
        {!isUser && m.grounding != null && <Grounding data={m.grounding} />}
        {actions.length > 0 && (
          <div className="ai-actions">
            {actions.map((a, i) => {
              const isReg = a.kind === 'REGISTER_CLASS';
              const done = isReg && a.sessionId != null && booked.has(a.sessionId);
              return (
                <button key={i} type="button"
                  className={`btn btn-sm ${isReg ? 'btn-primary' : 'btn-secondary'}`}
                  disabled={done}
                  onClick={() => onAction(a)}>
                  {done ? '✓ Đã đăng ký' : a.label}
                </button>
              );
            })}
          </div>
        )}
      </div>
    </div>
  );
}

function Grounding({ data }: { data: unknown }) {
  if (!data || typeof data !== 'object') return null;
  const d = data as Record<string, unknown>;

  // Gói tập
  if (typeof d.PlanName === 'string') {
    const rem = d.RemainingClasses == null ? 'không giới hạn buổi' : `còn ${d.RemainingClasses} lượt`;
    return (
      <p className="ai-grounding">
        <strong>{String(d.PlanName)}</strong>{d.PlanCode ? ` (mã ${String(d.PlanCode)})` : ''}
        {d.StartDate ? ` · ${dmy(String(d.StartDate))}` : ''}{d.EndDate ? ` – ${dmy(String(d.EndDate))}` : ''} · {rem}
      </p>
    );
  }

  // Lịch tập / lớp có thể đăng ký
  const today = Array.isArray(d.Today) ? (d.Today as Array<Record<string, unknown>>) : [];
  const items = Array.isArray(d.Items) ? (d.Items as Array<Record<string, unknown>>) : [];
  const isAvailable = d.Kind === 'AVAILABLE';
  if (today.length + items.length > 0) {
    const row = (it: Record<string, unknown>, i: number) => (
      <li key={i}>
        {it.StartTime ? hm(String(it.StartTime)) : ''} · {String(it.ClassName ?? 'Lớp tập')}
        {it.Room ? `, phòng ${String(it.Room)}` : ''}{it.Coach ? `, HLV ${String(it.Coach)}` : ''}
        {it.SlotsLeft != null ? ` — còn ${String(it.SlotsLeft)} chỗ` : ''}
      </li>
    );
    return (
      <div className="ai-grounding">
        {today.length > 0 && <><span className="muted">Hôm nay:</span><ul>{today.map(row)}</ul></>}
        {items.length > 0 && <><span className="muted">{isAvailable ? 'Lớp có thể đăng ký:' : 'Sắp tới:'}</span><ul>{items.map(row)}</ul></>}
      </div>
    );
  }
  return null;
}
