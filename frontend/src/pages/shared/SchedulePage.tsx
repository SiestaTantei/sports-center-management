import { SessionBoard } from '../../components/SessionBoard';

export default function SchedulePage() {
  return (
    <main className="page">
      <div className="page-head">
        <div>
          <h1 className="page-title">Lịch &amp; Đặt lớp học</h1>
          <p className="page-sub">Xem lịch phòng, HLV, số chỗ trống · đặt lớp hộ hội viên · huỷ lớp và điểm danh tại lớp.</p>
        </div>
      </div>
      <SessionBoard deskMode />
    </main>
  );
}
