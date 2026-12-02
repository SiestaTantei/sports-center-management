import { SessionBoard } from '../../components/SessionBoard';

export default function SchedulePage() {
  return (
    <main className="page">
      <div className="page-head">
        <div>
          <h1 className="page-title">Lịch lớp</h1>
          <p className="page-sub">Tra cứu nhanh lớp, HLV, phòng và số chỗ còn trống để tư vấn hội viên.</p>
        </div>
      </div>
      <SessionBoard />
    </main>
  );
}
