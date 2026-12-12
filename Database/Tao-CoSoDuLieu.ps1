

param(

    [string]$Server = '(localdb)\mssqllocaldb',

    [switch]$KhongDuLieuMau,

    [switch]$GiuCoSoDuLieuCu

)



$ErrorActionPreference = 'Stop'

$thuMuc = $PSScriptRoot

if (-not (Get-Command sqlcmd -ErrorAction SilentlyContinue)) {

    throw 'Không tìm thấy sqlcmd. Cài "SQL Server Command Line Utilities" hoặc chạy các script .sql bằng SSMS / Azure Data Studio.'

}



$cacScript = @()

if (-not $GiuCoSoDuLieuCu) { $cacScript += '00_XoaCoSoDuLieu.sql' }

$cacScript += '01_TaoCoSoDuLieu.sql', '02_RangBuocBoSung.sql', '03_DuLieuDanhMuc.sql'

if (-not $KhongDuLieuMau) { $cacScript += '04_DuLieuMau.sql' }
$cacScript += '05_NoSql_SearchOutbox.sql'   # bảng outbox đồng bộ Elasticsearch (idempotent)



foreach ($file in $cacScript) {

    Write-Host ">> $file" -ForegroundColor Cyan

    & sqlcmd -S $Server -f 65001 -b -I -i (Join-Path $thuMuc $file)

    if ($LASTEXITCODE -ne 0) { throw "Script $file gặp lỗi (mã $LASTEXITCODE). Dừng." }

}

Write-Host 'Xong. Cơ sở dữ liệu HotelNoSQL_QuanLyKhachSan đã sẵn sàng.' -ForegroundColor Green

