import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import {
  ArrowRight, Bot, CalendarDays, CheckCircle2, Clock, Droplets, Dumbbell, Flame, Leaf, Package,
  ShieldCheck, Users, Waves,
} from 'lucide-react';
import { BrandMark } from '../../components/ui';
import { GymBackdrop } from '../../components/GymBackdrop';
import { MarketingNav } from './MarketingNav';
import { homeFor, useAuth } from '../../auth/authStore';
import '../../styles/landing.css';

export function LandingPage() {
  const auth = useAuth();
  const [heroBg, setHeroBg] = useState(0);
  useEffect(() => {
    const els = Array.from(document.querySelectorAll<HTMLElement>('[data-reveal]:not([data-reveal="in"])'));
    if (!('IntersectionObserver' in window)) {
      els.forEach((el) => el.setAttribute('data-reveal', 'in'));
      return;
    }
    const io = new IntersectionObserver((entries) => {
      entries.forEach((en) => {
        if (en.isIntersecting) {
          en.target.setAttribute('data-reveal', 'in');
          io.unobserve(en.target);
        }
      });
    }, { threshold: 0.12, rootMargin: '0px 0px -40px 0px' });
    els.forEach((el) => io.observe(el));
    return () => io.disconnect();
  }, []);

  // Nền hero: chuyển cảnh giữa các ảnh gym thực tế.
  useEffect(() => {
    if (typeof window === 'undefined' || window.matchMedia('(prefers-reduced-motion: reduce)').matches) return;
    const id = setInterval(() => setHeroBg((b) => (b + 1) % HERO_BG.length), 6000);
    return () => clearInterval(id);
  }, []);

  return (
    <main className="lp">
      <MarketingNav />

      {/* Hero */}
      <section className="lp-section lp-hero">
        <div className="lp-hero-bg" aria-hidden="true">
          {HERO_BG.map((u, i) => (
            <div key={u} className={`lp-hero-slide${i === heroBg ? ' on' : ''}`} style={{ backgroundImage: `url("${u}")` }} />
          ))}
        </div>
        <span className="lp-blob b1"></span>
        <span className="lp-blob b2"></span>
        <div className="lp-wrap lp-hero-grid">
          <div>
            <span className="lp-eyebrow" data-reveal style={{ transitionDelay: '0ms' }}>
              <ShieldCheck size={14} aria-hidden="true" /> Trung tâm Thể thao & HLV AI
            </span>
            <h1 data-reveal style={{ transitionDelay: '90ms' }}>
              Tập đúng lớp. Trả đúng gói.<br />
              <span className="accent">Không cần giấy tờ.</span>
            </h1>
            <p className="lead" data-reveal style={{ transitionDelay: '180ms' }}>
              Đặt lịch thời gian thực, điểm danh qua QR, HLV AI tạo giáo án riêng theo mục tiêu — mọi
              thứ đều nằm trong điện thoại của bạn.
            </p>
            <div className="lp-hero-cta" data-reveal style={{ transitionDelay: '270ms' }}>
              {auth ? (
                <Link to={homeFor(auth.user.roleCode)} className="btn btn-primary lp-btn-arrow">Vào ứng dụng <ArrowRight size={18} aria-hidden="true" /></Link>
              ) : (
                <>
                  <Link to="/register" className="btn btn-primary lp-btn-arrow">Đăng ký ngay <ArrowRight size={18} aria-hidden="true" /></Link>
                  <Link to="/login" className="btn btn-outline">Đăng nhập</Link>
                </>
              )}
            </div>
            <div className="lp-hero-stats" data-reveal style={{ transitionDelay: '360ms' }}>
              {HERO_STATS.map((s) => (
                <div key={s.label} className="lp-hero-stat">
                  <b>{s.text ? s.text : <CountUp to={s.num!} suffix={s.suffix} />}</b> <span>{s.label}</span>
                </div>
              ))}
            </div>
          </div>
          <div className="lp-hero-visual" data-reveal style={{ transitionDelay: '150ms' }}>
            <div className="ring r1"></div>
            <div className="ring r2"></div>
            <AthleteIllustration />
            <div className="chip-float ok"><CheckCircle2 size={16} aria-hidden="true" /> Tuần này: 4 buổi</div>
            <div className="chip-float tl"><Clock size={16} aria-hidden="true" /> 05:30 – 22:00</div>
          </div>
        </div>
      </section>

      {/* Marquee */}
      <section className="lp-section lp-marquee" aria-hidden="true">
        <div className="lp-wrap">
          <div className="lp-marquee-track">
            {[...MARQUEE, ...MARQUEE].map((t, i) => (
              <span key={i} className="lp-marquee-item">{t}</span>
            ))}
          </div>
        </div>
      </section>

      {/* Zones */}
      <section className="lp-section" id="zones">
        <div className="lp-wrap">
          <div className="lp-head" data-reveal="left">
            <div>
              <span className="lp-eyebrow"><Flame size={14} aria-hidden="true" /> Những không gian tập</span>
              <h2 className="lp-h2">5 khu tập chuyên biệt</h2>
            </div>
            <p className="lp-lead">Mỗi khu có lớp học theo thời gian thực, bộ môn riêng, đủ năng lượng cho mọi loại tập luyện.</p>
          </div>
          <Zones />
        </div>
      </section>

      {/* Schedule preview */}
      <section className="lp-section" id="schedule">
        <div className="lp-wrap">
          <div className="lp-head">
            <div>
              <span className="lp-eyebrow"><CalendarDays size={14} aria-hidden="true" /> Lịch lớp đang mở</span>
              <h2 className="lp-h2">Giữ chỗ ngay hôm nay</h2>
            </div>
            <p className="lp-lead">Gym & CrossFit, Yoga & Pilates, Boxing & Kickfit, Bơi lội — lớp nhỏ, HLV sát.</p>
          </div>
          <ClassPreview />
        </div>
      </section>

      {/* Coaches */}
      <section className="lp-section" id="coaches">
        <div className="lp-wrap">
          <div className="lp-head">
            <div>
              <span className="lp-eyebrow"><Users size={14} aria-hidden="true" /> Đội ngũ HLV</span>
              <h2 className="lp-h2">HLV dẫn dắt hiệu suất</h2>
            </div>
            <p className="lp-lead">Chứng chỉ quốc tế, dạy theo kỹ thuật chuẩn, hỗ trợ tạo lộ trình tập riêng.</p>
          </div>
          <Coaches />
        </div>
      </section>

      {/* Pricing */}
      <section className="lp-section" id="membership">
        <div className="lp-wrap">
          <div className="lp-head">
            <div>
              <span className="lp-eyebrow"><Package size={14} aria-hidden="true" /> Chọn gói tập</span>
              <h2 className="lp-h2">Membership tiers</h2>
            </div>
            <p className="lp-lead">Bắt đầu ngay hôm nay. Gói dùng chung toàn khu Gym & quản lý tiến độ cùng AI 24/7.</p>
          </div>
          <Pricing />
        </div>
      </section>

      {/* FAQ */}
      <section className="lp-section" id="faq">
        <div className="lp-wrap">
          <div className="lp-head">
            <div>
              <span className="lp-eyebrow"><Bot size={14} aria-hidden="true" /> Giải đáp nhanh</span>
              <h2 className="lp-h2">Câu hỏi thường gặp</h2>
            </div>
            <p className="lp-lead">Mọi thứ về học phí, giờ tập, thanh toán và chuyển lớp — đều có câu trả lời ngay.</p>
          </div>
          <Faq />
        </div>
      </section>

      {/* CTA */}
      <section className="lp-section">
        <div className="lp-wrap">
          <div className="lp-cta">
            <h2>Sẵn sàng bắt đầu?</h2>
            <p>Đăng ký hôm nay để nhận buổi đo InBody và tư vấn lộ trình tập cùng HLV.</p>
            <div className="lp-hero-cta">
              <Link to="/register" className="btn btn-primary">Đăng ký ngay <ArrowRight size={18} aria-hidden="true" /></Link>
              <Link to="/login" className="btn btn-on-dark">Đăng nhập</Link>
            </div>
          </div>
        </div>
      </section>

      <SiteFooter />
    </main>
  );
}

function CountUp({ to, suffix = '' }: { to: number; suffix?: string }) {
  const [n, setN] = useState(0);
  useEffect(() => {
    if (typeof window !== 'undefined' && window.matchMedia('(prefers-reduced-motion: reduce)').matches) {
      setN(to);
      return;
    }
    let raf = 0;
    const start = performance.now();
    const dur = 1100;
    const tick = (t: number) => {
      const p = Math.min(1, (t - start) / dur);
      setN(Math.round(to * (1 - Math.pow(1 - p, 3))));
      if (p < 1) raf = requestAnimationFrame(tick);
    };
    raf = requestAnimationFrame(tick);
    return () => cancelAnimationFrame(raf);
  }, [to]);
  return <>{n}{suffix}</>;
}

type HeroStat = { label: string; text?: string; num?: number; suffix?: string };
const HERO_STATS: HeroStat[] = [
  { num: 4, label: 'Bộ môn chính' },
  { num: 20, suffix: '+', label: 'Phòng tập chuyên biệt' },
  { text: 'QR', label: 'Điểm danh & thanh toán' },
  { text: 'AI', label: 'Giáo án riêng mỗi người' },
];

/** Ảnh gym thực tế (Unsplash) — có nền tối/màu dự phòng nếu không tải được. */
const photo = (id: string, w = 1600) => `https://images.unsplash.com/${id}?auto=format&fit=crop&w=${w}&q=70`;
const HERO_BG = [
  photo('photo-1534438327276-14e5300c3a48'),
  photo('photo-1571902943202-507ec2618e8f'),
  photo('photo-1517836357463-d25dfeac3438'),
  photo('photo-1583454110551-21f2fa2afe61'),
];

const MARQUEE = [
  'AI PERFORMANCE COACH', 'LIVE CLASS BOOKING', 'VIETQR INSTANT PAY',
  'INBODY TRACKING', 'ZERO WAIT DESK', 'ĐẶT LỊCH TRONG 3 GIÂY',
];

function AthleteIllustration() {
  const [ex, setEx] = useState(0);
  useEffect(() => {
    if (typeof window === 'undefined' || window.matchMedia('(prefers-reduced-motion: reduce)').matches) return;
    const id = setInterval(() => setEx((e) => (e + 1) % 2), 3800);
    return () => clearInterval(id);
  }, []);

  return (
    <div className="ath-stage">
      <GymBackdrop className="ath-scene" />
      <svg
        className={`ath scene-${ex}`}
        viewBox="0 0 260 260"
        width="300"
        height="300"
        role="img"
        aria-label="Minh hoạ người tập: đẩy tạ và hít đất"
      >
        <defs>
          <radialGradient id="athGlow" cx="50%" cy="42%" r="42%">
            <stop offset="0%" stopColor="#2fe0a8" stopOpacity="0.45" />
            <stop offset="60%" stopColor="#2563eb" stopOpacity="0.22" />
            <stop offset="100%" stopColor="#172554" stopOpacity="0" />
          </radialGradient>
          <linearGradient id="plateGrad" x1="0" y1="0" x2="0" y2="1">
            <stop offset="0%" stopColor="#bfdbfe" />
            <stop offset="100%" stopColor="#2563eb" />
          </linearGradient>
        </defs>

        {/* Halo / ánh sáng chân dung */}
        <circle cx="130" cy="120" r="92" fill="url(#athGlow)" />

        {/* ── Pose 1: Đẩy tạ (overhead press) ─────────────────────────────── */}
        <g className="pose pose-press">
          <g stroke="#f0f7fe" strokeWidth="14" strokeLinecap="round" fill="none">
            <line x1="130" y1="150" x2="112" y2="226" />
            <line x1="130" y1="150" x2="148" y2="226" />
          </g>
          <rect x="118" y="92" width="24" height="62" rx="12" fill="#dfe8ff" />
          <circle cx="130" cy="64" r="16" fill="#ffb27a" />
          {/* tay + tạ nâng lên/xuống cùng nhau */}
          <g className="press-lift">
            <line x1="121" y1="98" x2="110" y2="54" stroke="#f0f7fe" strokeWidth="12" strokeLinecap="round" />
            <line x1="139" y1="98" x2="150" y2="54" stroke="#f0f7fe" strokeWidth="12" strokeLinecap="round" />
            <line x1="90" y1="50" x2="170" y2="50" stroke="#cbd5e1" strokeWidth="7" strokeLinecap="round" />
            <rect x="84" y="33" width="14" height="34" rx="5" fill="url(#plateGrad)" />
            <rect x="162" y="33" width="14" height="34" rx="5" fill="url(#plateGrad)" />
            <circle cx="110" cy="52" r="6.5" fill="#ffb27a" />
            <circle cx="150" cy="52" r="6.5" fill="#ffb27a" />
          </g>
        </g>

        {/* ── Pose 2: Hít đất (push-up) ───────────────────────────────────── */}
        <g className="pose pose-pushup">
          {/* chân chống (cố định) */}
          <g stroke="#f0f7fe" strokeWidth="14" strokeLinecap="round" fill="none">
            <line x1="182" y1="160" x2="232" y2="196" />
          </g>
          <circle cx="234" cy="198" r="6.5" fill="#ffb27a" />
          {/* thân trên hạ lên/xuống */}
          <g className="push-move">
            <rect x="96" y="146" width="92" height="20" rx="10" fill="#dfe8ff" transform="rotate(-9 130 156)" />
            <circle cx="82" cy="150" r="15" fill="#ffb27a" />
            <g stroke="#f0f7fe" strokeWidth="12" strokeLinecap="round" fill="none">
              <line x1="104" y1="158" x2="100" y2="197" />
              <line x1="122" y1="160" x2="120" y2="197" strokeOpacity="0.6" />
            </g>
          </g>
          {/* tay chống đất (cố định) */}
          <circle cx="100" cy="199" r="6.5" fill="#ffb27a" />
          <circle cx="120" cy="199" r="6.5" fill="#ffb27a" opacity="0.6" />
        </g>
      </svg>
    </div>
  );
}

const ZONES = [
  { icon: <Dumbbell size={26} aria-hidden="true" />, color: 'var(--sp-hiit)', img: photo('photo-1534438327276-14e5300c3a48', 900), title: 'Strength & Power', desc: 'Sàn tạ Olympic & Power Racks chuẩn quốc tế, bê tông–cao su giảm chấn.' },
  { icon: <Flame size={26} aria-hidden="true" />, color: '#ef4444', img: photo('photo-1549719386-74dfcbf7dbed', 900), title: 'Boxing & Combat', desc: 'Sàn đấu gỗ–thép đen cùng bao cát da cho Boxing & Kickfit.' },
  { icon: <Leaf size={26} aria-hidden="true" />, color: 'var(--sp-yoga)', img: photo('photo-1544367567-0f2fcb009e0b', 900), title: 'Studio Zen', desc: 'Yoga & Pilates ánh sáng dịu, phục hồi cột sống.' },
  { icon: <Waves size={26} aria-hidden="true" />, color: 'var(--sp-boxing)', img: photo('photo-1571019613454-1cb2f99b2d8b', 900), title: 'Cardio Panorama', desc: 'Máy chạy bộ, Rowing, Assault Bike theo khung kính tràn.' },
  { icon: <Droplets size={26} aria-hidden="true" />, color: '#0ea5e9', img: photo('photo-1530549387789-4c1017266635', 900), title: 'Aqua Pool', desc: 'Hồ bơi 4 mùa 25m chuẩn làn bơi, nước ấm quanh năm.' },
];

function Zones() {
  return (
    <div className="lp-grid cols-3">
      {ZONES.map((z, i) => (
        <div key={i} className="lp-zone" data-reveal="zoom" style={{ transitionDelay: `${i * 70}ms` }}>
          <div className="lp-zone-top" style={{ backgroundColor: z.color, backgroundImage: `url("${z.img}")` }}>
            <span className="ico">{z.icon}</span>
          </div>
          <div className="lp-zone-body">
            <h3>{z.title}</h3>
            <p>{z.desc}</p>
            <span className="cap">Xem lịch lớp →</span>
          </div>
        </div>
      ))}
    </div>
  );
}

function ClassPreview() {
  const classes = [
    { title: 'Chạy bộ', type: 'Cardio', time: 'Thứ 2,4,6 · 06:30–07:30', room: 'Studio A (Tầng 2)', coach: 'HLV Trần Hoàng Long', slots: '16/20', status: 'Còn chỗ', tone: 'success' },
    { title: 'Yoga Phục Hồi Cột Sống', type: 'Yoga', time: 'Thứ 3,5,7 · 18:00–19:00', room: 'Studio A (Tầng 2)', coach: 'HLV Vũ Ngọc Ánh', slots: '19/20', status: 'Còn chỗ', tone: 'success' },
    { title: 'Boxing Cơ Bản & Tự Vệ', type: 'Boxing', time: 'Thứ 2,4,6 · 19:00–20:15', room: 'Phòng Boxing Ring', coach: 'HLV Trần Hoàng Long', slots: '15/15', status: 'Đầy', tone: 'danger' },
    { title: 'Bơi Sải Nâng Cao', type: 'Bơi', time: 'Thứ 7, CN · 08:00–09:30', room: 'Hồ bơi 4 mùa (Khu B)', coach: 'HLV Đỗ Tuấn Kiệt', slots: '7/12', status: 'Còn chỗ', tone: 'success' },
  ];
  return (
    <div className="lp-grid cols-4">
      {classes.map((c, i) => (
        <div key={c.title} className="lp-class" data-reveal="zoom" style={{ transitionDelay: `${i * 70}ms` }}>
          <div className="top">
            <span className="badge badge-info">{c.type}</span>
            <span className={`badge badge-${c.tone}`}>{c.status}</span>
          </div>
          <h3>{c.title}</h3>
          <div className="meta"><span>{c.time}</span><span>{c.room}</span><span>{c.coach}</span></div>
          <div className="foot"><span className="lp-cap">{c.slots}</span><button className="btn btn-sm btn-outline">Giữ chỗ</button></div>
        </div>
      ))}
    </div>
  );
}

function Coaches() {
  const coaches = [
    { name: 'Trần Hoàng Long', role: 'Gym & CrossFit', desc: 'Phụ trách 2 lớp tuần này', avatar: 'TL' },
    { name: 'Vũ Ngọc Ánh', role: 'Yoga & Pilates', desc: 'Phụ trách 1 lớp tuần này', avatar: 'NA' },
    { name: 'Đỗ Tuấn Kiệt', role: 'Bơi lội & Thể lực', desc: 'Phụ trách 1 lớp tuần này', avatar: 'TK' },
  ];
  return (
    <div className="lp-grid cols-3">
      {coaches.map((c, i) => (
        <div key={c.name} className="lp-coach" data-reveal="zoom" style={{ transitionDelay: `${i * 70}ms` }}>
          <div className="avatar-lg">{c.avatar}</div>
          <h3>{c.name}</h3>
          <span className="role">{c.role}</span>
          <p className="desc">{c.desc}</p>
          <button className="btn btn-sm btn-secondary" style={{ marginTop: 14 }}>Xem lịch →</button>
        </div>
      ))}
    </div>
  );
}

const PLANS = [
  { tag: null, title: 'Gói Cơ Bản', dur: '30 ngày', amount: '550.000₫', per: '/30 ngày', items: ['Tập toàn khu Gym', 'Tối đa 3 lớp nhóm/tuần', 'Đặt lịch & AI 24/7'] },
  { tag: 'PHỔ BIẾN · −10%', title: 'Gói Pro', dur: '90 ngày', amount: '1.490.000₫', per: '/90 ngày', items: ['Không giới hạn Gym, Yoga, Zumba', 'Đo InBody miễn phí hằng tháng', 'AI SportHub 24/7'], popular: true },
  { tag: 'TIẾT KIỆM 24%', title: 'Gói VIP', dur: '365 ngày', amount: '4.990.000₫', per: '/365 ngày', items: ['Full quyền lợi toàn trung tâm', 'Ưu tiên đặt lớp, 4 buổi PT 1-1', 'Tủ đồ riêng'] },
];

function Pricing() {
  return (
    <div className="lp-grid cols-3">
      {PLANS.map((p, i) => (
        <div key={p.title} className={`lp-price ${'popular' in p ? 'popular' : ''}`} data-reveal="zoom" style={{ transitionDelay: `${i * 90}ms` }}>
          {p.tag && <span className="tier-tag">{p.tag}</span>}
          <h3>{p.title}</h3>
          <div className="amount">{p.amount}<small>{p.per}</small></div>
          <span className="permo">Thời hạn liên tục {p.dur}</span>
          <ul>{p.items.map((it, i) => <li key={i}><CheckCircle2 size={16} aria-hidden="true" />{it}</li>)}</ul>
          <Link to="/login" className="btn btn-primary btn-block" style={{ marginTop: 24 }}>Đăng ký gói này</Link>
        </div>
      ))}
    </div>
  );
}

const FAQS = [
  { q: 'Người mới bắt đầu có tham gia lớp CrossFit / Boxing được không?', a: 'Hoàn toàn được. Mọi lớp được phân mức tạ và cường độ theo thể trạng, có HLV hướng dẫn kỹ thuật chuẩn từ buổi đầu.' },
  { q: 'Tôi có thể hủy hoặc đổi lớp đã đăng ký trước bao lâu?', a: 'Hỗ trợ hủy/đổi trước 1 giờ bắt đầu lớp; ghế sẽ được mở cho học viên khác.' },
  { q: 'Hệ thống hỗ trợ hình thức thanh toán & gia hạn gói nào?', a: 'Tiền mặt, thẻ POS, chuyển khoản/QR, và gia hạn qua điện thoại khi đăng nhập.' },
  { q: 'Trợ lý AI SportHub có sẵn trong mọi gói thành viên không?', a: 'Có. AI tạo giáo án riêng theo mục tiêu của mỗi hội viên trong mọi gói.' },
];

function Faq() {
  return (
    <div className="lp-faq">
      {FAQS.map((f, i) => (
        <details key={i} open={i === 0}>
          <summary>{f.q}</summary>
          <p>{f.a}</p>
        </details>
      ))}
    </div>
  );
}

function SiteFooter() {
  return (
    <footer className="lp-footer">
      <div className="lp-footer-inner">
        <div>
          <div className="brand-line"><BrandMark size={30} /> Nexus Sports</div>
          <p>Trung tâm Thể thao & Nền tảng Huấn luyện thông minh kết hợp đặt lịch thời gian thực và trợ lý AI.</p>
        </div>
        <div>
          <h4>Tại sao chọn Nexus?</h4>
          <p>Giờ tập gọn gàng</p>
          <p>Điểm danh QR & hoá đơn điện tử</p>
          <p>HLV AI tạo giáo án riêng</p>
        </div>
        <div>
          <h4>Liên hệ</h4>
          <p>Hotline: 1900 6868</p>
          <p>Giờ làm việc: 05:30 – 22:00</p>
          <p>Chi nhánh: Đại học FPT University TP. Hồ Chí Minh</p>
        </div>
      </div>
      <div className="lp-copy">© 2026 Nexus Sports Center · SWP391 Sports Center Management System.</div>
    </footer>
  );
}
