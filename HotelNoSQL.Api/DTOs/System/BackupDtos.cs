namespace HotelNoSQL.Api.DTOs.System;

public class BackupHistoryDto
{
    public int MaLichSu { get; set; }
    public string LoaiThaoTac { get; set; } = null!;
    public DateTime ThoiGianThucHien { get; set; }
    public string MaTaiKhoan { get; set; } = null!;

    public string? NguoiLam { get; set; }
    public string? DuongDanFile { get; set; }
    public string KetQua { get; set; } = null!;
    public string? GhiChu { get; set; }
    public string? TenCSDL { get; set; }
    public long? KichThuocBytes { get; set; }
    public int? ThoiLuongMs { get; set; }
    public string? NguonKichHoat { get; set; }
    public string? LyDo { get; set; }
    public int? MaBanNguon { get; set; }
    public bool? DaKiemTraHopLe { get; set; }
    public string? ThongBaoLoi { get; set; }
    public bool? FileTonTai { get; set; }
    public string? KiemTraSauPhucHoi { get; set; }
}

public class BackupRequest
{
    public string? ThuMuc { get; set; }
}

public class RestoreFileRequest
{
    public string DuongDanFile { get; set; } = null!;

    public string? LyDo { get; set; }
    public string? XacNhanTenCSDL { get; set; }
    public bool BoQuaBanAnToan { get; set; }
}

public class RestoreRequest
{
    public string? LyDo { get; set; }
    public string? XacNhanTenCSDL { get; set; }
    public bool BoQuaBanAnToan { get; set; }
}

public class BackupSettingsDto
{
    public string ThuMucMacDinh { get; set; } = null!;
}

public class RestorePreviewDto
{
    public string TenCSDL { get; set; } = null!;
    public string DuongDanFile { get; set; } = null!;
    public bool SanSang { get; set; }
    public string KetLuan { get; set; } = null!;
    public BackupVerifyResultDto KiemTra { get; set; } = null!;
    public DateTime? ThoiDiemBanSaoLuu { get; set; }
    public int SoThaoTacSeMat { get; set; }
    public int SoDatPhongMoiSeMat { get; set; }
    public int SoHoaDonMoiSeMat { get; set; }
    public List<string> CanhBao { get; set; } = [];
}

public class BackupVerifyResultDto
{
    public bool HopLe { get; set; }
    public string DuongDanFile { get; set; } = null!;
    public string ThongBao { get; set; } = null!;
    public DateTime KiemTraLuc { get; set; }
    public string? TenCSDLTrongFile { get; set; }
    public DateTime? ThoiDiemSaoLuuTrongFile { get; set; }
    public long? KichThuocBytes { get; set; }
    public bool? DungCSDL { get; set; }
}

