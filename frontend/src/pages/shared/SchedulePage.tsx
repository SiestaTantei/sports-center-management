import { useState } from 'react';
import { UserPlus, Users } from 'lucide-react';
import type { ClassSession } from '../../api/types';
import { SessionBoard } from '../../components/SessionBoard';
import { AttendanceRoster } from '../../components/AttendanceRoster';
import { DeskBookDialog, isBookable } from '../../components/BookingDialogs';

/** Lễ tân / quản lý: tra cứu lịch, đặt chỗ hộ hội viên, xem danh sách và điểm danh tại quầy. */
export default function SchedulePage() {
  const [booking, setBooking] = useState<ClassSession>();
  const [roster, setRoster] = useState<ClassSession>();

  return (
    <main className="page">
      <div className="page-head">
        <div>
          <h1 className="page-title">Lịch lớp & đặt chỗ</h1>
          <p className="page-sub">Tư vấn lớp, đặt chỗ hộ hội viên và điểm danh khi hội viên tới quầy.</p>
        </div>
      </div>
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

      <DeskBookDialog session={booking} onClose={() => setBooking(undefined)} />
      <AttendanceRoster session={roster} canCancel onClose={() => setRoster(undefined)} />
    </main>
  );
}
