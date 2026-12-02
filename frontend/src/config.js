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

export const ACTION_LABELS = {
  CREATE_USER: 'Tạo người dùng',
  UPDATE_USER: 'Cập nhật người dùng',
  DEACTIVATE_USER: 'Ngừng người dùng',
  CREATE_PLAN: 'Tạo gói tập',
  UPDATE_PLAN: 'Cập nhật gói tập',
  CREATE_SUBSCRIPTION: 'Tạo đăng ký gói',
  SELF_SUBSCRIBE: 'Hội viên tự đăng ký gói',
  ACTIVATE_SUBSCRIPTION: 'Kích hoạt gói',
  CANCEL_SUBSCRIPTION: 'Huỷ đăng ký gói',
  COUNTER_PAYMENT_CONFIRMED: 'Xác nhận thu tiền',
  ONLINE_PAYMENT_CONFIRMED: 'Thanh toán online',
  LOGIN: 'Đăng nhập',
  CREATE_BOOKING: 'Đặt lớp',
  CANCEL_BOOKING: 'Huỷ lớp',
};

export const ENTITY_TYPE_LABELS = {
  User: 'Người dùng',
  MembershipPlan: 'Gói tập',
  Subscription: 'Đăng ký gói',
  Payment: 'Thanh toán',
  Invoice: 'Hoá đơn',
  ClassBooking: 'Đặt lớp',
  ClassSession: 'Buổi học',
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
