# =============================================================================
#  setup-payos.ps1 — Bật / tắt cổng thanh toán payOS cho backend trên máy này
#
#  Cách dùng (từ thư mục gốc repo):
#     powershell -ExecutionPolicy Bypass -File .\setup-payos.ps1           # nhập khoá, bật payOS
#     powershell -ExecutionPolicy Bypass -File .\setup-payos.ps1 -Status   # xem đã cấu hình chưa
#     powershell -ExecutionPolicy Bypass -File .\setup-payos.ps1 -Off      # quay lại cổng giả lập (Mock)
#
#  Khoá được lưu bằng dotnet user-secrets (ngoài repo, chỉ trên máy này) — KHÔNG ghi vào
#  appsettings*.json hay commit lên git. Lấy 3 khoá ở my.payos.vn → Kênh thanh toán.
#  Dùng chung tài khoản payOS của nhóm: xin khoá từ chủ tài khoản qua tin nhắn riêng.
#  Sau khi chạy: khởi động lại API.
# =============================================================================
param(
    [switch]$Off,
    [switch]$Status
)

$ErrorActionPreference = 'Stop'
$apiProject = Join-Path $PSScriptRoot 'src\SportsCenterManagement.API'

if (-not (Get-Command 'dotnet' -ErrorAction SilentlyContinue)) {
    Write-Host "[LỖI] Không tìm thấy 'dotnet'. Cần cài .NET 8 SDK." -ForegroundColor Red
    exit 1
}

function Get-Secrets {
    $map = @{}
    foreach ($line in (& dotnet user-secrets list --project $apiProject 2>$null)) {
        $parts = $line -split ' = ', 2
        if ($parts.Count -eq 2) { $map[$parts[0]] = $parts[1] }
    }
    return $map
}

function Set-Secret([string]$key, [string]$value) {
    & dotnet user-secrets set $key $value --project $apiProject | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "Không ghi được $key vào user-secrets." }
}

function Read-Hidden([string]$prompt) {
    $secure = Read-Host -Prompt $prompt -AsSecureString
    $bstr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secure)
    try { return ([Runtime.InteropServices.Marshal]::PtrToStringBSTR($bstr)).Trim() }
    finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($bstr) }
}

$keys = @(
    @{ Name = 'Payment:PayOs:ClientId';    Label = 'Client ID';    Length = 36 },
    @{ Name = 'Payment:PayOs:ApiKey';      Label = 'API Key';      Length = 36 },
    @{ Name = 'Payment:PayOs:ChecksumKey'; Label = 'Checksum Key'; Length = 64 }
)

function Show-Status {
    $s = Get-Secrets
    $gateway = if ($s.ContainsKey('Payment:Gateway')) { $s['Payment:Gateway'] } else { '(mặc định Mock)' }
    Write-Host "Cổng thanh toán : $gateway"
    foreach ($k in $keys) {
        $state = if ($s[$k.Name]) { "đã đặt ($($s[$k.Name].Length) ký tự)" } else { 'CHƯA ĐẶT' }
        Write-Host ("{0,-15}: {1}" -f $k.Label, $state)
    }
}

if ($Status) { Show-Status; exit 0 }

if ($Off) {
    Set-Secret 'Payment:Gateway' 'Mock'
    Write-Host '==> Đã chuyển về cổng giả lập (Mock). Khoá payOS vẫn được giữ, chạy lại script để bật.' -ForegroundColor Green
    Write-Host '    Khởi động lại API để áp dụng.'
    exit 0
}

Write-Host '==> Cấu hình payOS (tiền THẬT — payOS không có môi trường test)' -ForegroundColor Cyan
Write-Host '    Ký tự gõ vào sẽ không hiện. Bỏ trống + Enter = giữ giá trị đang có.' -ForegroundColor DarkGray

$current = Get-Secrets
foreach ($k in $keys) {
    $has = [bool]$current[$k.Name]
    $prompt = if ($has) { "$($k.Label) (đang có — Enter để giữ)" } else { $k.Label }
    $value = Read-Hidden $prompt
    if (-not $value) {
        if ($has) { continue }
        Write-Host "[LỖI] Thiếu $($k.Label). Không thay đổi gì thêm." -ForegroundColor Red
        exit 1
    }
    if ($value.Length -ne $k.Length) {
        Write-Host "    Lưu ý: $($k.Label) thường dài $($k.Length) ký tự (bạn nhập $($value.Length)). Kiểm tra lại nếu API báo lỗi." -ForegroundColor Yellow
    }
    Set-Secret $k.Name $value
}

Set-Secret 'Payment:Gateway' 'PayOS'
Write-Host ''
Write-Host '==> Đã bật payOS:' -ForegroundColor Green
Show-Status
Write-Host ''
Write-Host 'Bước tiếp theo:'
Write-Host '  1. Khởi động lại API (thiếu khoá ⇒ API dừng ngay khi khởi động, kèm thông báo).'
Write-Host '  2. Thử bằng một gói giá thấp: khách quét QR, giữ trang mở ⇒ tự chuyển "Thanh toán thành công".'
Write-Host '  3. (Tuỳ chọn) Webhook: my.payos.vn → Kênh thanh toán → Webhook URL ='
Write-Host '     https://<địa-chỉ-public>/api/v1/payments/payos/webhook  (chạy máy cá nhân thì dùng ngrok http 5158)'
