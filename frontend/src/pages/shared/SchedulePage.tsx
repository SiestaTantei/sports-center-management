import { useState } from 'react';
import { useLocation } from 'react-router-dom';
import { UserPlus, Users, X } from 'lucide-react';
import type { ClassSession, UserResponse } from '../../api/types';
import { SessionBoard } from '../../components/SessionBoard';
import { AttendanceRoster } from '../../components/AttendanceRoster';
import { DeskBookDialog, isBookable } from '../../components/BookingDialogs';

/** Lễ tân / quản lý: tra cứu lịch, đặt chỗ hộ hội viên, xem danh sách học viên và hỗ trợ huỷ lớp tại quầy. */
export default function SchedulePage() {
  const location = useLocation();
  const navState = location.state as { member?: UserResponse } | null;
  const [targetMember, setTargetMember] = useState<UserResponse | undefined>(navState?.member);
  const [booking, setBooking] = useState<ClassSession>();
  const [roster, setRoster] = useState<ClassSession>();

  return (
    <main className="page">
      <div className="page-head">
        <div>
          <h1 className="page-title">Lịch lớp &amp; đặt chỗ</h1>
          <p className="page-sub">Tư vấn lớp, đặt chỗ hộ hội viên, xem danh sách học viên và hỗ trợ huỷ lớp tại quầy (điểm danh học viên do HLV thực hiện).</p>
        </div>
      </div>

      {targetMember && (
        <div className="alert alert-info">
          <span style={{ flex: 1 }}>
            Đang chọn sẵn hội viên <strong>{targetMember.fullName}</strong> ({targetMember.phone}
            {targetMember.memberProfile?.memberCode ? ` · #${targetMember.memberProfile.memberCode}` : ''}) — bấm <strong>Đặt hộ</strong> ở buổi học mong muốn để điền sẵn.
          </span>
          <button type="button" className="btn btn-sm btn-ghost" onClick={() => setTargetMember(undefined)}>
            <X size={15} /> Bỏ chọn
          </button>
        </div>
      )}

      <SessionBoard renderAction={(s) => s.status === 'CANCELLED' ? null : <>
        {isBookable(s) && (
          <button type="button" className="btn btn-sm btn-primary" onClick={() => setBooking(s)}>
            <UserPlus size={15} aria-hidden="true" /> Đặt hộ
          </button>
        )}
        <button type="button" className="btn btn-sm btn-ghost" onClick={() => setRoster(s)} aria-label={`Học viên lớp ${s.className}`}>
          <Users size={15} aria-hidden="true" /> Học viên
        </button>
      </>} />

      <DeskBookDialog session={booking} initialMember={targetMember} onClose={() => setBooking(undefined)} />
      <AttendanceRoster session={roster} canCancel onClose={() => setRoster(undefined)} />
    </main>
  );
}
