// Cấu hình chung cho frontend.
// Google Client ID dùng cho nút "Đăng nhập bằng Google" (Google Identity Services).
export const GOOGLE_CLIENT_ID =
  '1018340560483-24evha48hj15khu038ui9eps4lh3tddg.apps.googleusercontent.com';

export const ROLE_LABELS = {
  CENTER_MANAGER: 'Quản lý',
  RECEPTIONIST: 'Lễ tân',
  COACH: 'Huấn luyện viên',
  MEMBER: 'Hội viên',
};

export const STATUS_LABELS = {
  ACTIVE: 'Hoạt động',
  INACTIVE: 'Ngừng',
  LOCKED: 'Khoá',
};

export const SUBSCRIPTION_STATUS_LABELS = {
  PENDING_PAYMENT: 'Chờ thanh toán',
  ACTIVE: 'Đang hoạt động',
  EXPIRED: 'Hết hạn',
  CANCELLED: 'Đã huỷ',
};

export const FITNESS_GOALS = {
  WEIGHT_LOSS: 'Giảm cân',
  MUSCLE_GAIN: 'Tăng cơ',
  ENDURANCE: 'Sức bền',
  FLEXIBILITY: 'Dẻo dai',
  REHAB: 'Phục hồi',
  GENERAL_FITNESS: 'Thể lực chung',
};

export const EXPERIENCE_LEVELS = {
  BEGINNER: 'Mới bắt đầu',
  INTERMEDIATE: 'Trung cấp',
  ADVANCED: 'Nâng cao',
};
