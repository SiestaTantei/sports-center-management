/** Cảnh phòng gym tông navy (SVG thuần, không cần asset ngoài). Dùng làm nền cho Landing & Login. */
export function GymBackdrop({ className }: { className?: string }) {
  return (
    <svg className={className} viewBox="0 0 500 500" preserveAspectRatio="xMidYMid slice" aria-hidden="true">
      <defs>
        <linearGradient id="gsWall" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stopColor="#0e203f" /><stop offset="1" stopColor="#091530" /></linearGradient>
        <linearGradient id="gsFloor" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stopColor="#122a4f" /><stop offset="1" stopColor="#0a1a33" /></linearGradient>
      </defs>
      <rect width="500" height="500" fill="url(#gsWall)" />
      {/* Cửa sổ kính */}
      <g fill="#173158" opacity="0.75">
        <rect x="30" y="40" width="90" height="150" rx="6" />
        <rect x="140" y="40" width="90" height="150" rx="6" />
        <rect x="270" y="40" width="90" height="150" rx="6" />
        <rect x="380" y="40" width="90" height="150" rx="6" />
      </g>
      <g stroke="#254a7d" strokeWidth="3" opacity="0.5">
        <line x1="120" y1="40" x2="120" y2="190" /><line x1="230" y1="40" x2="230" y2="190" /><line x1="360" y1="40" x2="360" y2="190" />
      </g>
      {/* Sàn */}
      <rect y="330" width="500" height="170" fill="url(#gsFloor)" />
      <g stroke="#1c3a66" strokeWidth="3" opacity="0.55">
        <line x1="0" y1="362" x2="500" y2="362" /><line x1="0" y1="402" x2="500" y2="402" /><line x1="0" y1="452" x2="500" y2="452" />
      </g>
      {/* Squat rack (trái) */}
      <g stroke="#2a5288" strokeWidth="9" strokeLinecap="round" fill="none" opacity="0.95">
        <line x1="52" y1="330" x2="52" y2="150" /><line x1="120" y1="330" x2="120" y2="150" />
        <line x1="44" y1="158" x2="128" y2="158" /><line x1="30" y1="205" x2="142" y2="205" />
      </g>
      <g fill="#3a6db3"><circle cx="30" cy="205" r="12" /><circle cx="142" cy="205" r="12" /></g>
      {/* Giá tạ đơn (phải) */}
      <rect x="356" y="252" width="124" height="12" rx="4" fill="#2a5288" />
      <rect x="356" y="300" width="124" height="12" rx="4" fill="#2a5288" />
      <g fill="#3a6db3">
        <rect x="372" y="230" width="10" height="24" rx="3" /><rect x="386" y="230" width="10" height="24" rx="3" />
        <rect x="405" y="230" width="10" height="24" rx="3" /><rect x="419" y="230" width="10" height="24" rx="3" />
        <rect x="438" y="230" width="10" height="24" rx="3" /><rect x="452" y="230" width="10" height="24" rx="3" />
      </g>
      {/* Ghế bench (nền giữa) */}
      <g stroke="#264d84" strokeWidth="8" fill="none" opacity="0.7" strokeLinecap="round">
        <line x1="200" y1="300" x2="300" y2="300" /><line x1="215" y1="300" x2="215" y2="332" /><line x1="285" y1="300" x2="285" y2="332" />
      </g>
      {/* Accent cam nhỏ (đĩa tạ) */}
      <g fill="#f97316" opacity="0.85"><circle cx="384" cy="332" r="9" /><circle cx="468" cy="332" r="9" /></g>
    </svg>
  );
}
