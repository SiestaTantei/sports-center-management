# =============================================================================
#  dev.ps1 — Chạy toàn bộ dự án (backend + frontend) chỉ với 1 lệnh
#  Cách dùng (từ thư mục gốc repo):
#     powershell -ExecutionPolicy Bypass -File .\dev.ps1
#  Yêu cầu: .NET 8 SDK và Node.js 18+ đã cài sẵn.
# =============================================================================
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$apiProject = Join-Path $root 'src\SportsCenterManagement.API'
$frontend = Join-Path $root 'frontend'

function Assert-Command($name, $hint) {
    if (-not (Get-Command $name -ErrorAction SilentlyContinue)) {
        Write-Host "[LỖI] Không tìm thấy '$name'. $hint" -ForegroundColor Red
        exit 1
    }
}

Assert-Command 'dotnet' 'Cần cài .NET 8 SDK: https://dotnet.microsoft.com/download'
Assert-Command 'npm'    'Cần cài Node.js 18+: https://nodejs.org'

# 1) Khởi động backend ở cửa sổ riêng (mặc định http://localhost:5158)
Write-Host '==> Khoi dong BACKEND (http://localhost:5158) ...' -ForegroundColor Cyan
Start-Process -FilePath 'dotnet' `
    -ArgumentList @('run', '--project', $apiProject) `
    -WorkingDirectory $root

Write-Host '    Cho backend khoi dong (8s)...' -ForegroundColor DarkGray
Start-Sleep -Seconds 8

# 2) Cài dependency frontend nếu chưa có
if (-not (Test-Path (Join-Path $frontend 'node_modules'))) {
    Write-Host '==> Cai dependency frontend (npm install) ...' -ForegroundColor Cyan
    Push-Location $frontend
    npm install
    Pop-Location
}

# 3) Khởi động frontend (http://localhost:5173)
Write-Host '==> Khoi dong FRONTEND (http://localhost:5173) ...' -ForegroundColor Green
Write-Host '    Mo trinh duyet tai: http://localhost:5173' -ForegroundColor Green
Write-Host '    Dang nhap demo: manager@nexussport.vn / Password@123' -ForegroundColor DarkGray
Write-Host '    (Dong cua so nay de tat frontend; backend o cua so rieng)' -ForegroundColor DarkGray
Push-Location $frontend
npm run dev
Pop-Location
