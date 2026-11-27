using System;
using System.Data;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;
using BlinkBlink.Domain.Entities.Catalog;
using BlinkBlink.Domain.Interfaces;
using BlinkBlink.Infrastructure.Data;

namespace BlinkBlink.Infrastructure.Repositories;

/// <summary>
/// Triển khai Repository cho thực thể SanPhamTrangSuc bằng ADO.NET thuần.
/// Khớp 100% với Class Diagram kỹ thuật và XML sơ đồ phân hệ sản phẩm.
/// </summary>
public class SanPhamRepository : ISanPhamRepository
{
    private readonly DatabaseHelper _dbHelper;

    public SanPhamRepository(DatabaseHelper dbHelper)
    {
        _dbHelper = dbHelper ?? throw new ArgumentNullException(nameof(dbHelper));
    }

    public SanPhamRepository(string connectionString) : this(new DatabaseHelper(connectionString))
    {
    }

    public bool LuuSanPham(SanPhamTrangSuc sp)
    {
        if (sp == null)
        {
            throw new ArgumentNullException(nameof(sp), "Sản phẩm không được để trống.");
        }

        const string sql = @"
            IF EXISTS (SELECT 1 FROM dbo.SanPhamTrangSuc WHERE MaSanPham = @MaSanPham)
            BEGIN
                UPDATE dbo.SanPhamTrangSuc
                SET TenSanPham = @TenSanPham,
                    MaDanhMuc = @MaDanhMuc,
                    ChatLieu = @ChatLieu,
                    Size = @Size,
                    GiaNhap = @GiaNhap,
                    GiaBan = @GiaBan,
                    TrangThai = @TrangThai,
                    HinhAnh = @HinhAnh,
                    PhanTramGiamGia = @PhanTramGiamGia,
                    MaNhom = @MaNhom,
                    TyLeLoiNhuan = @TyLeLoiNhuan,
                    IsHidden = @IsHidden
                WHERE MaSanPham = @MaSanPham;
            END
            ELSE
            BEGIN
                INSERT INTO dbo.SanPhamTrangSuc (MaSanPham, TenSanPham, MaDanhMuc, ChatLieu, Size, GiaNhap, GiaBan, TrangThai, HinhAnh, PhanTramGiamGia, MaNhom, TyLeLoiNhuan, IsHidden)
                VALUES (@MaSanPham, @TenSanPham, @MaDanhMuc, @ChatLieu, @Size, @GiaNhap, @GiaBan, @TrangThai, @HinhAnh, @PhanTramGiamGia, @MaNhom, @TyLeLoiNhuan, @IsHidden);
            END";

        var parameters = new[]
        {
            new SqlParameter("@MaSanPham", SqlDbType.VarChar, 50) { Value = sp.MaSanPham },
            new SqlParameter("@TenSanPham", SqlDbType.NVarChar, 200) { Value = sp.TenSanPham },
            new SqlParameter("@MaDanhMuc", SqlDbType.VarChar, 50) { Value = sp.MaDanhMuc },
            new SqlParameter("@ChatLieu", SqlDbType.NVarChar, 100) { Value = sp.ChatLieu },
            new SqlParameter("@Size", SqlDbType.NVarChar, 20) { Value = (object?)sp.Size ?? DBNull.Value },
            new SqlParameter("@GiaNhap", SqlDbType.Decimal) { Precision = 18, Scale = 2, Value = sp.GiaNhap },
            new SqlParameter("@GiaBan", SqlDbType.Decimal) { Precision = 18, Scale = 2, Value = sp.GiaBan },
            new SqlParameter("@TrangThai", SqlDbType.NVarChar, 50) { Value = sp.TrangThai },
            new SqlParameter("@HinhAnh", SqlDbType.NVarChar, 500) { Value = (object?)sp.HinhAnh ?? DBNull.Value },
            new SqlParameter("@PhanTramGiamGia", SqlDbType.Int) { Value = sp.PhanTramGiamGia },
            new SqlParameter("@MaNhom", SqlDbType.NVarChar, 50) { Value = string.IsNullOrWhiteSpace(sp.MaNhom) ? "0" : sp.MaNhom },
            new SqlParameter("@TyLeLoiNhuan", SqlDbType.Decimal) { Precision = 5, Scale = 2, Value = sp.TyLeLoiNhuan },
            new SqlParameter("@IsHidden", SqlDbType.Bit) { Value = sp.IsHidden }
        };

        return _dbHelper.ExecuteNonQuery(sql, parameters) > 0;
    }

    public SanPhamTrangSuc? TimTheoId(string maSanPham)
    {
        if (string.IsNullOrWhiteSpace(maSanPham))
        {
            return null;
        }

        const string sql = @"
            SELECT s.MaSanPham, s.TenSanPham, s.MaDanhMuc, s.ChatLieu, s.Size, s.GiaNhap, s.GiaBan, s.TrangThai, s.HinhAnh, s.PhanTramGiamGia, s.MaNhom, s.TyLeLoiNhuan, s.IsHidden,
                   d.TenDanhMuc, d.MoTa AS MoTaDanhMuc,
                   n.TenNhom, n.MoTa AS MoTaNhom,
                   (ISNULL((SELECT SUM(nk.SoLuong) FROM dbo.ChiTietNhapKho nk INNER JOIN dbo.PhieuNhapKho pn ON nk.MaPhieuNhap = pn.MaPhieuNhap WHERE nk.MaSanPham = s.MaSanPham AND (pn.TrangThai = 'DaDuyet' OR pn.TrangThai = '1')), 0)
                    - ISNULL((SELECT SUM(chd.SoLuong) FROM dbo.ChiTietHoaDon chd INNER JOIN dbo.HoaDon hd ON chd.SoHoaDon = hd.MaHoaDon WHERE chd.MaSanPham = s.MaSanPham AND hd.TrangThaiDonHang != 'DaHuy'), 0)
                    + ISNULL((SELECT SUM(ctk.ChenhLech) FROM dbo.ChiTietKiemKe ctk INNER JOIN dbo.PhieuKiemKe pk ON ctk.MaPhieuKiemKe = pk.MaPhieuKiemKe WHERE ctk.MaSanPham = s.MaSanPham AND (pk.TrangThai = 'DaDuyet' OR pk.TrangThaiDuyet = 1)), 0)) AS SoLuongTonKho
            FROM dbo.SanPhamTrangSuc s
            LEFT JOIN dbo.DanhMuc d ON s.MaDanhMuc = d.MaDanhMuc
            LEFT JOIN dbo.NhomSanPham n ON s.MaNhom = n.MaNhom
            WHERE s.MaSanPham = @MaSanPham;";

        using var cmd = _dbHelper.CreateCommand(sql, out var ownsConnection);
        try
        {
            cmd.Parameters.Add(new SqlParameter("@MaSanPham", SqlDbType.VarChar, 50) { Value = maSanPham.Trim() });

            using var reader = cmd.ExecuteReader();
            if (reader.Read())
            {
                return MapReaderToSanPham(reader);
            }

            return null;
        }
        finally
        {
            if (ownsConnection) cmd.Connection.Dispose();
        }
    }

    public List<SanPhamTrangSuc> LayTatCa()
    {
        var list = new List<SanPhamTrangSuc>();
        const string sql = @"
            SELECT s.MaSanPham, s.TenSanPham, s.MaDanhMuc, s.ChatLieu, s.Size, s.GiaNhap, s.GiaBan, s.TrangThai, s.HinhAnh, s.PhanTramGiamGia, s.MaNhom, s.TyLeLoiNhuan, s.IsHidden,
                   d.TenDanhMuc, d.MoTa AS MoTaDanhMuc,
                   n.TenNhom, n.MoTa AS MoTaNhom,
                   (ISNULL((SELECT SUM(nk.SoLuong) FROM dbo.ChiTietNhapKho nk INNER JOIN dbo.PhieuNhapKho pn ON nk.MaPhieuNhap = pn.MaPhieuNhap WHERE nk.MaSanPham = s.MaSanPham AND (pn.TrangThai = 'DaDuyet' OR pn.TrangThai = '1')), 0)
                    - ISNULL((SELECT SUM(chd.SoLuong) FROM dbo.ChiTietHoaDon chd INNER JOIN dbo.HoaDon hd ON chd.SoHoaDon = hd.MaHoaDon WHERE chd.MaSanPham = s.MaSanPham AND hd.TrangThaiDonHang != 'DaHuy'), 0)
                    + ISNULL((SELECT SUM(ctk.ChenhLech) FROM dbo.ChiTietKiemKe ctk INNER JOIN dbo.PhieuKiemKe pk ON ctk.MaPhieuKiemKe = pk.MaPhieuKiemKe WHERE ctk.MaSanPham = s.MaSanPham AND (pk.TrangThai = 'DaDuyet' OR pk.TrangThaiDuyet = 1)), 0)) AS SoLuongTonKho
            FROM dbo.SanPhamTrangSuc s
            LEFT JOIN dbo.DanhMuc d ON s.MaDanhMuc = d.MaDanhMuc
            LEFT JOIN dbo.NhomSanPham n ON s.MaNhom = n.MaNhom
            ORDER BY s.MaSanPham ASC;";

        using var conn = _dbHelper.GetConnection();
        using var cmd = new SqlCommand(sql, conn);
        using var reader = cmd.ExecuteReader();

        while (reader.Read())
        {
            list.Add(MapReaderToSanPham(reader));
        }

        return list;
    }

    public List<SanPhamTrangSuc> LayTheoNhom(string maNhom)
    {
        var list = new List<SanPhamTrangSuc>();
        if (string.IsNullOrWhiteSpace(maNhom)) return list;

        const string sql = @"
            SELECT s.MaSanPham, s.TenSanPham, s.MaDanhMuc, s.ChatLieu, s.Size, s.GiaNhap, s.GiaBan, s.TrangThai, s.HinhAnh, s.PhanTramGiamGia, s.MaNhom, s.TyLeLoiNhuan, s.IsHidden,
                   d.TenDanhMuc, d.MoTa AS MoTaDanhMuc,
                   n.TenNhom, n.MoTa AS MoTaNhom,
                   (ISNULL((SELECT SUM(nk.SoLuong) FROM dbo.ChiTietNhapKho nk INNER JOIN dbo.PhieuNhapKho pn ON nk.MaPhieuNhap = pn.MaPhieuNhap WHERE nk.MaSanPham = s.MaSanPham AND (pn.TrangThai = 'DaDuyet' OR pn.TrangThai = '1')), 0)
                    - ISNULL((SELECT SUM(chd.SoLuong) FROM dbo.ChiTietHoaDon chd INNER JOIN dbo.HoaDon hd ON chd.SoHoaDon = hd.MaHoaDon WHERE chd.MaSanPham = s.MaSanPham AND hd.TrangThaiDonHang != 'DaHuy'), 0)
                    + ISNULL((SELECT SUM(ctk.ChenhLech) FROM dbo.ChiTietKiemKe ctk INNER JOIN dbo.PhieuKiemKe pk ON ctk.MaPhieuKiemKe = pk.MaPhieuKiemKe WHERE ctk.MaSanPham = s.MaSanPham AND (pk.TrangThai = 'DaDuyet' OR pk.TrangThaiDuyet = 1)), 0)) AS SoLuongTonKho
            FROM dbo.SanPhamTrangSuc s
            LEFT JOIN dbo.DanhMuc d ON s.MaDanhMuc = d.MaDanhMuc
            LEFT JOIN dbo.NhomSanPham n ON s.MaNhom = n.MaNhom
            WHERE s.MaNhom = @MaNhom
            ORDER BY s.MaSanPham ASC;";

        using var conn = _dbHelper.GetConnection();
        using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.Add(new SqlParameter("@MaNhom", SqlDbType.NVarChar, 50) { Value = maNhom.Trim() });
        using var reader = cmd.ExecuteReader();

        while (reader.Read())
        {
            list.Add(MapReaderToSanPham(reader));
        }

        return list;
    }

    public Task<List<SanPhamTrangSuc>> LayTheoNhomAsync(string maNhom, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(LayTheoNhom(maNhom));
    }

    public bool KiemTraPhatSinhGiaoDich(string maSanPham, out string lyDo)
    {
        lyDo = string.Empty;
        if (string.IsNullOrWhiteSpace(maSanPham))
        {
            return false;
        }

        const string sql = @"
            SELECT 
                (SELECT COUNT(1) FROM dbo.ChiTietNhapKho WHERE MaSanPham = @MaSP) AS SoNhapKho,
                (SELECT COUNT(1) FROM dbo.ChiTietHoaDon WHERE MaSanPham = @MaSP) AS SoHoaDon,
                (SELECT COUNT(1) FROM dbo.ChiTietKiemKe WHERE MaSanPham = @MaSP) AS SoKiemKe,
                (SELECT COUNT(1) FROM dbo.PhieuBaoHanh WHERE MaSanPham = @MaSP) AS SoBaoHanh;";

        using var conn = _dbHelper.GetConnection();
        using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.Add(new SqlParameter("@MaSP", SqlDbType.VarChar, 50) { Value = maSanPham.Trim() });

        using var reader = cmd.ExecuteReader();
        if (reader.Read())
        {
            var soNhapKho = reader.GetInt32(0);
            var soHoaDon = reader.GetInt32(1);
            var soKiemKe = reader.GetInt32(2);
            var soBaoHanh = reader.GetInt32(3);

            if (soNhapKho > 0)
            {
                lyDo = "Sản phẩm đã từng có phiếu nhập hàng vào kho.";
                return true;
            }
            if (soHoaDon > 0)
            {
                lyDo = "Sản phẩm đã từng phát sinh hóa đơn bán hàng.";
                return true;
            }
            if (soKiemKe > 0)
            {
                lyDo = "Sản phẩm đã từng nằm trong biên bản kiểm kê kho.";
                return true;
            }
            if (soBaoHanh > 0)
            {
                lyDo = "Sản phẩm đã từng phát sinh phiếu tiếp nhận bảo hành.";
                return true;
            }
        }

        return false;
    }

    public bool XoaSanPham(string maSanPham)
    {
        if (string.IsNullOrWhiteSpace(maSanPham))
        {
            return false;
        }

        const string sql = @"
            DELETE FROM dbo.ChiTietGioHang WHERE MaSanPham = @MaSP;
            DELETE FROM dbo.SanPhamTrangSuc WHERE MaSanPham = @MaSP;";

        return _dbHelper.ExecuteNonQuery(sql, new[]
        {
            new SqlParameter("@MaSP", SqlDbType.VarChar, 50) { Value = maSanPham.Trim() }
        }) > 0;
    }

    public Task<(bool CoGiaoDich, string LyDo)> KiemTraPhatSinhGiaoDichAsync(string maSanPham, CancellationToken cancellationToken = default)
    {
        var coGiaoDich = KiemTraPhatSinhGiaoDich(maSanPham, out var lyDo);
        return Task.FromResult((coGiaoDich, lyDo));
    }

    public Task<bool> XoaSanPhamAsync(string maSanPham, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(XoaSanPham(maSanPham));
    }

    public Task<bool> LuuSanPhamAsync(SanPhamTrangSuc sp, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(LuuSanPham(sp));
    }

    public Task<SanPhamTrangSuc?> TimTheoIdAsync(string maSanPham, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(TimTheoId(maSanPham));
    }

    public Task<List<SanPhamTrangSuc>> LayTatCaAsync(CancellationToken cancellationToken = default)
    {
        return Task.FromResult(LayTatCa());
    }

    private static SanPhamTrangSuc MapReaderToSanPham(SqlDataReader reader)
    {
        var hinhAnh = string.Empty;
        try
        {
            var ordHinhAnh = reader.GetOrdinal("HinhAnh");
            if (!reader.IsDBNull(ordHinhAnh))
            {
                hinhAnh = reader.GetString(ordHinhAnh);
            }
        }
        catch (IndexOutOfRangeException)
        {
            // Tránh lỗi nếu truy vấn không select cột HinhAnh
        }

        var phanTramGiamGia = 0;
        try
        {
            var ordDiscount = reader.GetOrdinal("PhanTramGiamGia");
            if (!reader.IsDBNull(ordDiscount))
            {
                phanTramGiamGia = reader.GetInt32(ordDiscount);
            }
        }
        catch (IndexOutOfRangeException)
        {
            // Tránh lỗi nếu truy vấn không select cột PhanTramGiamGia
        }

        var tyLeLoiNhuan = 0m;
        try
        {
            var ordMargin = reader.GetOrdinal("TyLeLoiNhuan");
            if (!reader.IsDBNull(ordMargin))
            {
                tyLeLoiNhuan = reader.GetDecimal(ordMargin);
            }
        }
        catch (IndexOutOfRangeException)
        {
            // Tránh lỗi nếu truy vấn không select cột TyLeLoiNhuan
        }

        var isHidden = false;
        try
        {
            var ordHidden = reader.GetOrdinal("IsHidden");
            if (!reader.IsDBNull(ordHidden))
            {
                isHidden = reader.GetBoolean(ordHidden);
            }
        }
        catch (IndexOutOfRangeException)
        {
            // Tránh lỗi nếu truy vấn không select cột IsHidden
        }

        var sp = new SanPhamTrangSuc(
            maSanPham: reader.GetString(reader.GetOrdinal("MaSanPham")),
            tenSanPham: reader.GetString(reader.GetOrdinal("TenSanPham")),
            maDanhMuc: reader.GetString(reader.GetOrdinal("MaDanhMuc")),
            chatLieu: reader.GetString(reader.GetOrdinal("ChatLieu")),
            size: reader.IsDBNull(reader.GetOrdinal("Size")) ? string.Empty : reader.GetString(reader.GetOrdinal("Size")),
            giaNhap: reader.GetDecimal(reader.GetOrdinal("GiaNhap")),
            giaBan: reader.GetDecimal(reader.GetOrdinal("GiaBan")),
            trangThai: reader.GetString(reader.GetOrdinal("TrangThai")),
            hinhAnh: hinhAnh,
            phanTramGiamGia: phanTramGiamGia,
            maNhom: "0",
            tyLeLoiNhuan: tyLeLoiNhuan,
            isHidden: isHidden
        );

        var maNhom = "0";
        try
        {
            var ordNhom = reader.GetOrdinal("MaNhom");
            if (!reader.IsDBNull(ordNhom))
            {
                maNhom = reader.GetString(ordNhom);
            }
        }
        catch (IndexOutOfRangeException)
        {
            // Tránh lỗi nếu truy vấn không select cột MaNhom
        }
        sp.MaNhom = string.IsNullOrWhiteSpace(maNhom) ? "0" : maNhom;

        try
        {
            var ordTenNhom = reader.GetOrdinal("TenNhom");
            if (!reader.IsDBNull(ordTenNhom))
            {
                var tenNhom = reader.GetString(ordTenNhom);
                if (!string.IsNullOrWhiteSpace(tenNhom))
                {
                    var moTaNhom = string.Empty;
                    try
                    {
                        var ordMoTaNhom = reader.GetOrdinal("MoTaNhom");
                        if (!reader.IsDBNull(ordMoTaNhom)) moTaNhom = reader.GetString(ordMoTaNhom);
                    }
                    catch (IndexOutOfRangeException) { }

                    sp.NhomSanPham = new NhomSanPham(sp.MaNhom, tenNhom, moTaNhom);
                }
            }
        }
        catch (IndexOutOfRangeException)
        {
            // Tránh lỗi nếu truy vấn không select cột TenNhom
        }

        var soLuongTon = 0;
        try
        {
            var ordTon = reader.GetOrdinal("SoLuongTonKho");
            if (!reader.IsDBNull(ordTon))
            {
                soLuongTon = Convert.ToInt32(reader.GetValue(ordTon));
            }
        }
        catch (IndexOutOfRangeException)
        {
            // Tránh lỗi nếu truy vấn không select cột SoLuongTonKho
        }

        soLuongTon = Math.Max(0, soLuongTon);
        sp.SoLuongTon = soLuongTon;

        // Tự động đồng bộ trạng thái sản phẩm theo tồn kho thực tế
        if (soLuongTon > 0 && !string.Equals(sp.TrangThai, "DangBaoHanh", StringComparison.OrdinalIgnoreCase))
        {
            sp.TrangThai = "SanSang";
        }
        else if (soLuongTon == 0 && !string.Equals(sp.TrangThai, "DangBaoHanh", StringComparison.OrdinalIgnoreCase))
        {
            if (string.Equals(sp.TrangThai, "DaBan", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(sp.TrangThai, "SanSang", StringComparison.OrdinalIgnoreCase))
            {
                sp.TrangThai = "HetHang";
            }
        }

        if (!reader.IsDBNull(reader.GetOrdinal("TenDanhMuc")))
        {
            sp.DanhMuc = new DanhMuc(
                maDanhMuc: sp.MaDanhMuc,
                tenDanhMuc: reader.GetString(reader.GetOrdinal("TenDanhMuc")),
                moTa: reader.IsDBNull(reader.GetOrdinal("MoTaDanhMuc")) ? string.Empty : reader.GetString(reader.GetOrdinal("MoTaDanhMuc"))
            );
        }

        return sp;
    }
}
