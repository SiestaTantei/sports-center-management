-- Mua gói lần 2+: phân biệt gói đầu / gia hạn / nâng cấp và lưu số buổi chuyển từ gói trước.
-- Idempotent — ReceptionistSchemaInitializer cũng tự chạy đoạn này lúc API khởi động.
ALTER TABLE subscriptions
    ADD COLUMN IF NOT EXISTS purchase_type VARCHAR(20)
        CHECK (purchase_type IS NULL OR purchase_type IN ('NEW', 'RENEW', 'UPGRADE')),
    ADD COLUMN IF NOT EXISTS carried_over_classes INT NOT NULL DEFAULT 0
        CHECK (carried_over_classes >= 0);
