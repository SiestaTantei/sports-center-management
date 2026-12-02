import { SessionBoard } from '../../components/SessionBoard';

export default function MemberSchedule() {
  return (
    <main className="page">
      <div className="page-head">
        <div>
          <h1 className="page-title">Lịch lớp</h1>
          <p className="page-sub">Xem các buổi học theo tuần, số chỗ còn trống cập nhật theo thời gian thực.</p>
        </div>
      </div>
      <SessionBoard showBookingHint />
    </main>
  );
}
