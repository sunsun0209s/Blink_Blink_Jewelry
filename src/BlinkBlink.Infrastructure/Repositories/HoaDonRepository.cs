using System;
using System.Collections.Generic;
using System.Data;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;
using BlinkBlink.Domain.Entities.Catalog;
using BlinkBlink.Domain.Entities.Customers;
using BlinkBlink.Domain.Entities.Identity;
using BlinkBlink.Domain.Entities.Orders;
using BlinkBlink.Domain.Interfaces;
using BlinkBlink.Infrastructure.Data;

namespace BlinkBlink.Infrastructure.Repositories;

/// <summary>
/// Triển khai Repository cho thực thể HoaDon bằng ADO.NET thuần.
/// Khớp 100% với Class Diagram kỹ thuật và XML sơ đồ phân hệ bán hàng.
/// </summary>
public class HoaDonRepository : IHoaDonRepository
{
    private readonly DatabaseHelper _dbHelper;

    public HoaDonRepository(DatabaseHelper dbHelper)
    {
        _dbHelper = dbHelper ?? throw new ArgumentNullException(nameof(dbHelper));
    }

    public HoaDonRepository(string connectionString) : this(new DatabaseHelper(connectionString))
    {
    }

    public bool LuuHoaDon(HoaDon hd)
    {
        if (hd == null)
        {
            throw new ArgumentNullException(nameof(hd), "Hóa đơn không được để trống.");
        }

        using var session = _dbHelper.OpenSession();
        var conn = session.Connection;
        var tx = session.Transaction;

        try
        {
            const string sqlHoaDon = @"
                IF EXISTS (SELECT 1 FROM dbo.HoaDon WHERE MaHoaDon = @MaHoaDon)
                BEGIN
                    UPDATE dbo.HoaDon
                    SET NgayLap = @NgayLap,
                        MaKhachHang = CASE 
                            WHEN EXISTS (SELECT 1 FROM dbo.NguoiDung WHERE MaNguoiDung = @MaKhachHang) THEN @MaKhachHang
                            WHEN EXISTS (SELECT 1 FROM dbo.KhachHang WHERE MaKhachHang = @MaKhachHang) THEN (SELECT TOP 1 MaNguoiDung FROM dbo.KhachHang WHERE MaKhachHang = @MaKhachHang)
                            ELSE @MaKhachHang
                        END,
                        MaNhanVien = CASE 
                            WHEN @MaNhanVien IS NULL THEN NULL
                            WHEN EXISTS (SELECT 1 FROM dbo.NguoiDung WHERE MaNguoiDung = @MaNhanVien) THEN @MaNhanVien
                            WHEN EXISTS (SELECT 1 FROM dbo.NhanVien WHERE MaNhanVien = @MaNhanVien) THEN (SELECT TOP 1 MaNguoiDung FROM dbo.NhanVien WHERE MaNhanVien = @MaNhanVien)
                            ELSE @MaNhanVien
                        END,
                        DiaChiGiaoHang = @DiaChiGiaoHang,
                        SoDienThoaiNhan = @SoDienThoaiNhan,
                        PhuongThucThanhToan = @PhuongThucThanhToan,
                        TrangThaiDonHang = @TrangThaiDonHang,
                        TongTienHang = @TongTienHang,
                        TienGiamGia = @TienGiamGia,
                        TongThanhToan = @TongThanhToan,
                        GhiChu = @GhiChu
                    WHERE MaHoaDon = @MaHoaDon;
                END
                ELSE
                BEGIN
                    INSERT INTO dbo.HoaDon (MaHoaDon, NgayLap, MaKhachHang, MaNhanVien, DiaChiGiaoHang, SoDienThoaiNhan, PhuongThucThanhToan, TrangThaiDonHang, TongTienHang, TienGiamGia, TongThanhToan, GhiChu)
                    VALUES (@MaHoaDon, @NgayLap, 
                        CASE 
                            WHEN EXISTS (SELECT 1 FROM dbo.NguoiDung WHERE MaNguoiDung = @MaKhachHang) THEN @MaKhachHang
                            WHEN EXISTS (SELECT 1 FROM dbo.KhachHang WHERE MaKhachHang = @MaKhachHang) THEN (SELECT TOP 1 MaNguoiDung FROM dbo.KhachHang WHERE MaKhachHang = @MaKhachHang)
                            ELSE @MaKhachHang
                        END, 
                        CASE 
                            WHEN @MaNhanVien IS NULL THEN NULL
                            WHEN EXISTS (SELECT 1 FROM dbo.NguoiDung WHERE MaNguoiDung = @MaNhanVien) THEN @MaNhanVien
                            WHEN EXISTS (SELECT 1 FROM dbo.NhanVien WHERE MaNhanVien = @MaNhanVien) THEN (SELECT TOP 1 MaNguoiDung FROM dbo.NhanVien WHERE MaNhanVien = @MaNhanVien)
                            ELSE @MaNhanVien
                        END, 
                        @DiaChiGiaoHang, @SoDienThoaiNhan, @PhuongThucThanhToan, @TrangThaiDonHang, @TongTienHang, @TienGiamGia, @TongThanhToan, @GhiChu);
                END";

            using (var cmdHd = new SqlCommand(sqlHoaDon, conn, tx))
            {
                cmdHd.Parameters.Add(new SqlParameter("@MaHoaDon", SqlDbType.VarChar, 50) { Value = hd.MaHoaDon });
                cmdHd.Parameters.Add(new SqlParameter("@NgayLap", SqlDbType.DateTime2) { Value = hd.NgayLap });
                cmdHd.Parameters.Add(new SqlParameter("@MaKhachHang", SqlDbType.VarChar, 50) { Value = hd.MaKhachHang });
                cmdHd.Parameters.Add(new SqlParameter("@MaNhanVien", SqlDbType.VarChar, 50) { Value = (object?)hd.MaNhanVien ?? DBNull.Value });
                cmdHd.Parameters.Add(new SqlParameter("@DiaChiGiaoHang", SqlDbType.NVarChar, 500) { Value = hd.DiaChiGiaoHang });
                cmdHd.Parameters.Add(new SqlParameter("@SoDienThoaiNhan", SqlDbType.VarChar, 20) { Value = hd.SoDienThoaiNhan });
                cmdHd.Parameters.Add(new SqlParameter("@PhuongThucThanhToan", SqlDbType.NVarChar, 50) { Value = hd.PhuongThucThanhToan });
                cmdHd.Parameters.Add(new SqlParameter("@TrangThaiDonHang", SqlDbType.NVarChar, 50) { Value = hd.TrangThaiDonHang });
                cmdHd.Parameters.Add(new SqlParameter("@TongTienHang", SqlDbType.Decimal) { Precision = 18, Scale = 2, Value = hd.TongTienHang });
                cmdHd.Parameters.Add(new SqlParameter("@TienGiamGia", SqlDbType.Decimal) { Precision = 18, Scale = 2, Value = hd.TienGiamGia });
                cmdHd.Parameters.Add(new SqlParameter("@TongThanhToan", SqlDbType.Decimal) { Precision = 18, Scale = 2, Value = hd.TongThanhToan });
                cmdHd.Parameters.Add(new SqlParameter("@GhiChu", SqlDbType.NVarChar, 500) { Value = (object?)hd.GhiChu ?? DBNull.Value });
                cmdHd.ExecuteNonQuery();
            }

            // Xóa và ghi lại các dòng chi tiết
            const string sqlDeleteCt = "DELETE FROM dbo.ChiTietHoaDon WHERE SoHoaDon = @SoHoaDon;";
            using (var cmdDel = new SqlCommand(sqlDeleteCt, conn, tx))
            {
                cmdDel.Parameters.Add(new SqlParameter("@SoHoaDon", SqlDbType.VarChar, 50) { Value = hd.MaHoaDon });
                cmdDel.ExecuteNonQuery();
            }

            if (hd.ChiTietHoaDons != null && hd.ChiTietHoaDons.Count > 0)
            {
                const string sqlInsertCt = @"
                    INSERT INTO dbo.ChiTietHoaDon (SoHoaDon, MaSanPham, DonGia, SoLuong, PhanTramGiamGia)
                    VALUES (@SoHoaDon, @MaSanPham, @DonGia, @SoLuong, @PhanTramGiamGia);";

                foreach (var ct in hd.ChiTietHoaDons)
                {
                    using var cmdCt = new SqlCommand(sqlInsertCt, conn, tx);
                    cmdCt.Parameters.Add(new SqlParameter("@SoHoaDon", SqlDbType.VarChar, 50) { Value = hd.MaHoaDon });
                    cmdCt.Parameters.Add(new SqlParameter("@MaSanPham", SqlDbType.VarChar, 50) { Value = ct.MaSanPham });
                    cmdCt.Parameters.Add(new SqlParameter("@DonGia", SqlDbType.Decimal) { Precision = 18, Scale = 2, Value = ct.DonGia });
                    cmdCt.Parameters.Add(new SqlParameter("@SoLuong", SqlDbType.Int) { Value = ct.SoLuong });
                    cmdCt.Parameters.Add(new SqlParameter("@PhanTramGiamGia", SqlDbType.Int) { Value = ct.PhanTramGiamGia });
                    cmdCt.ExecuteNonQuery();
                }
            }

            session.Commit();
            return true;
        }
        catch
        {
            session.Rollback();
            throw;
        }
    }

    public HoaDon? TimTheoMa(string maHoaDon)
    {
        if (string.IsNullOrWhiteSpace(maHoaDon))
        {
            return null;
        }

        const string sql = @"
            SELECT h.MaHoaDon, h.NgayLap, h.MaKhachHang, h.MaNhanVien, h.DiaChiGiaoHang, h.SoDienThoaiNhan,
                   h.PhuongThucThanhToan, h.TrangThaiDonHang, h.TongTienHang, h.TienGiamGia, h.TongThanhToan, h.GhiChu,
                   uKh.HoTen AS TenKhachHang, uKh.SoDienThoai AS SdtKhachHang, uKh.TenDangNhap AS TenDangNhapKhachHang, kh.MaKhachHang AS MaDinhDanhKhachHang, kh.NgaySinh AS NgaySinhKhachHang,
                   uNv.HoTen AS TenNhanVien, nv.MaNhanVien AS MaDinhDanhNhanVien
            FROM dbo.HoaDon h
            LEFT JOIN dbo.NguoiDung uKh ON h.MaKhachHang = uKh.MaNguoiDung
            LEFT JOIN dbo.KhachHang kh ON uKh.MaNguoiDung = kh.MaNguoiDung
            LEFT JOIN dbo.NguoiDung uNv ON h.MaNhanVien = uNv.MaNguoiDung
            LEFT JOIN dbo.NhanVien nv ON uNv.MaNguoiDung = nv.MaNguoiDung
            WHERE h.MaHoaDon = @MaHoaDon;";

        using var conn = _dbHelper.GetConnection();
        using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.Add(new SqlParameter("@MaHoaDon", SqlDbType.VarChar, 50) { Value = maHoaDon.Trim() });

        HoaDon? hd = null;
        using (var reader = cmd.ExecuteReader())
        {
            if (reader.Read())
            {
                hd = MapReaderToHoaDon(reader);
            }
        }

        if (hd != null)
        {
            hd.ChiTietHoaDons = LayChiTietHoaDon(hd.MaHoaDon);
        }

        return hd;
    }

    public List<HoaDon> LayTheoKhachHang(string maKH)
    {
        var list = new List<HoaDon>();
        if (string.IsNullOrWhiteSpace(maKH))
        {
            return list;
        }

        const string sql = @"
            SELECT h.MaHoaDon, h.NgayLap, h.MaKhachHang, h.MaNhanVien, h.DiaChiGiaoHang, h.SoDienThoaiNhan,
                   h.PhuongThucThanhToan, h.TrangThaiDonHang, h.TongTienHang, h.TienGiamGia, h.TongThanhToan, h.GhiChu,
                   uKh.HoTen AS TenKhachHang, uKh.SoDienThoai AS SdtKhachHang, uKh.TenDangNhap AS TenDangNhapKhachHang, kh.MaKhachHang AS MaDinhDanhKhachHang, kh.NgaySinh AS NgaySinhKhachHang,
                   uNv.HoTen AS TenNhanVien, nv.MaNhanVien AS MaDinhDanhNhanVien
            FROM dbo.HoaDon h
            LEFT JOIN dbo.NguoiDung uKh ON h.MaKhachHang = uKh.MaNguoiDung
            LEFT JOIN dbo.KhachHang kh ON uKh.MaNguoiDung = kh.MaNguoiDung
            LEFT JOIN dbo.NguoiDung uNv ON h.MaNhanVien = uNv.MaNguoiDung
            LEFT JOIN dbo.NhanVien nv ON uNv.MaNguoiDung = nv.MaNguoiDung
            WHERE h.MaKhachHang = @MaKhachHang 
               OR kh.MaKhachHang = @MaKhachHang
               OR (h.SoDienThoaiNhan = (SELECT TOP 1 SoDienThoai FROM dbo.NguoiDung WHERE MaNguoiDung = @MaKhachHang OR MaNguoiDung IN (SELECT MaNguoiDung FROM dbo.KhachHang WHERE MaKhachHang = @MaKhachHang)) 
                   AND h.SoDienThoaiNhan IS NOT NULL AND h.SoDienThoaiNhan <> '' AND h.SoDienThoaiNhan <> '0000000000')
            ORDER BY h.NgayLap DESC;";

        using var conn = _dbHelper.GetConnection();
        using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.Add(new SqlParameter("@MaKhachHang", SqlDbType.VarChar, 50) { Value = maKH.Trim() });

        using (var reader = cmd.ExecuteReader())
        {
            while (reader.Read())
            {
                list.Add(MapReaderToHoaDon(reader));
            }
        }

        foreach (var hd in list)
        {
            hd.ChiTietHoaDons = LayChiTietHoaDon(hd.MaHoaDon);
        }

        return list;
    }

    public List<HoaDon> LayDanhSachDonHang()
    {
        var list = new List<HoaDon>();

        const string sql = @"
            SELECT h.MaHoaDon, h.NgayLap, h.MaKhachHang, h.MaNhanVien, h.DiaChiGiaoHang, h.SoDienThoaiNhan,
                   h.PhuongThucThanhToan, h.TrangThaiDonHang, h.TongTienHang, h.TienGiamGia, h.TongThanhToan, h.GhiChu,
                   uKh.HoTen AS TenKhachHang, uKh.SoDienThoai AS SdtKhachHang, uKh.TenDangNhap AS TenDangNhapKhachHang, kh.MaKhachHang AS MaDinhDanhKhachHang, kh.NgaySinh AS NgaySinhKhachHang,
                   uNv.HoTen AS TenNhanVien, nv.MaNhanVien AS MaDinhDanhNhanVien
            FROM dbo.HoaDon h
            LEFT JOIN dbo.NguoiDung uKh ON h.MaKhachHang = uKh.MaNguoiDung
            LEFT JOIN dbo.KhachHang kh ON uKh.MaNguoiDung = kh.MaNguoiDung
            LEFT JOIN dbo.NguoiDung uNv ON h.MaNhanVien = uNv.MaNguoiDung
            LEFT JOIN dbo.NhanVien nv ON uNv.MaNguoiDung = nv.MaNguoiDung
            ORDER BY h.NgayLap DESC;";

        using var conn = _dbHelper.GetConnection();
        using var cmd = new SqlCommand(sql, conn);

        using (var reader = cmd.ExecuteReader())
        {
            while (reader.Read())
            {
                list.Add(MapReaderToHoaDon(reader));
            }
        }

        foreach (var hd in list)
        {
            hd.ChiTietHoaDons = LayChiTietHoaDon(hd.MaHoaDon);
        }

        return list;
    }

    public bool CapNhatHoaDon(HoaDon hd)
    {
        if (hd == null)
        {
            return false;
        }

        const string sql = @"
            UPDATE dbo.HoaDon
            SET MaNhanVien = CASE 
                    WHEN @MaNhanVien IS NULL THEN NULL
                    WHEN EXISTS (SELECT 1 FROM dbo.NguoiDung WHERE MaNguoiDung = @MaNhanVien) THEN @MaNhanVien
                    WHEN EXISTS (SELECT 1 FROM dbo.NhanVien WHERE MaNhanVien = @MaNhanVien) THEN (SELECT TOP 1 MaNguoiDung FROM dbo.NhanVien WHERE MaNhanVien = @MaNhanVien)
                    ELSE @MaNhanVien
                END,
                TrangThaiDonHang = @TrangThaiDonHang,
                GhiChu = @GhiChu,
                TongTienHang = @TongTienHang,
                TienGiamGia = @TienGiamGia,
                TongThanhToan = @TongThanhToan
            WHERE MaHoaDon = @MaHoaDon;";

        var parameters = new[]
        {
            new SqlParameter("@MaHoaDon", SqlDbType.VarChar, 50) { Value = hd.MaHoaDon },
            new SqlParameter("@MaNhanVien", SqlDbType.VarChar, 50) { Value = (object?)hd.MaNhanVien ?? DBNull.Value },
            new SqlParameter("@TrangThaiDonHang", SqlDbType.NVarChar, 50) { Value = hd.TrangThaiDonHang },
            new SqlParameter("@GhiChu", SqlDbType.NVarChar, 500) { Value = (object?)hd.GhiChu ?? DBNull.Value },
            new SqlParameter("@TongTienHang", SqlDbType.Decimal) { Precision = 18, Scale = 2, Value = hd.TongTienHang },
            new SqlParameter("@TienGiamGia", SqlDbType.Decimal) { Precision = 18, Scale = 2, Value = hd.TienGiamGia },
            new SqlParameter("@TongThanhToan", SqlDbType.Decimal) { Precision = 18, Scale = 2, Value = hd.TongThanhToan }
        };

        return _dbHelper.ExecuteNonQuery(sql, parameters) > 0;
    }

    public Task<bool> LuuHoaDonAsync(HoaDon hd, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(LuuHoaDon(hd));
    }

    public Task<HoaDon?> TimTheoMaAsync(string maHoaDon, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(TimTheoMa(maHoaDon));
    }

    public Task<List<HoaDon>> LayTheoKhachHangAsync(string maKH, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(LayTheoKhachHang(maKH));
    }

    public Task<List<HoaDon>> LayDanhSachDonHangAsync(CancellationToken cancellationToken = default)
    {
        return Task.FromResult(LayDanhSachDonHang());
    }

    public Task<bool> CapNhatHoaDonAsync(HoaDon hd, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(CapNhatHoaDon(hd));
    }

    private List<ChiTietHoaDon> LayChiTietHoaDon(string soHoaDon)
    {
        var list = new List<ChiTietHoaDon>();
        const string sql = @"
            SELECT c.SoHoaDon, c.MaSanPham, c.DonGia, c.SoLuong, ISNULL(c.PhanTramGiamGia, 0) AS PhanTramGiamGiaCT,
                   s.TenSanPham, s.MaDanhMuc, s.ChatLieu, s.Size, s.GiaNhap, s.GiaBan, s.TrangThai, s.HinhAnh, s.PhanTramGiamGia
            FROM dbo.ChiTietHoaDon c
            LEFT JOIN dbo.SanPhamTrangSuc s ON c.MaSanPham = s.MaSanPham
            WHERE c.SoHoaDon = @SoHoaDon;";

        using var conn = _dbHelper.GetConnection();
        using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.Add(new SqlParameter("@SoHoaDon", SqlDbType.VarChar, 50) { Value = soHoaDon });

        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            var ct = new ChiTietHoaDon(
                soHoaDon: reader.GetString(reader.GetOrdinal("SoHoaDon")),
                maSanPham: reader.GetString(reader.GetOrdinal("MaSanPham")),
                donGia: reader.GetDecimal(reader.GetOrdinal("DonGia")),
                soLuong: reader.GetInt32(reader.GetOrdinal("SoLuong")),
                phanTramGiamGia: reader.GetInt32(reader.GetOrdinal("PhanTramGiamGiaCT"))
            );

            if (!reader.IsDBNull(reader.GetOrdinal("TenSanPham")))
            {
                ct.SanPham = new SanPhamTrangSuc(
                    maSanPham: ct.MaSanPham,
                    tenSanPham: reader.GetString(reader.GetOrdinal("TenSanPham")),
                    maDanhMuc: reader.GetString(reader.GetOrdinal("MaDanhMuc")),
                    chatLieu: reader.GetString(reader.GetOrdinal("ChatLieu")),
                    size: reader.IsDBNull(reader.GetOrdinal("Size")) ? string.Empty : reader.GetString(reader.GetOrdinal("Size")),
                    giaNhap: reader.GetDecimal(reader.GetOrdinal("GiaNhap")),
                    giaBan: reader.GetDecimal(reader.GetOrdinal("GiaBan")),
                    trangThai: reader.GetString(reader.GetOrdinal("TrangThai")),
                    hinhAnh: reader.IsDBNull(reader.GetOrdinal("HinhAnh")) ? string.Empty : reader.GetString(reader.GetOrdinal("HinhAnh")),
                    phanTramGiamGia: reader.IsDBNull(reader.GetOrdinal("PhanTramGiamGia")) ? 0 : reader.GetInt32(reader.GetOrdinal("PhanTramGiamGia"))
                );
            }

            list.Add(ct);
        }

        return list;
    }

    private static HoaDon MapReaderToHoaDon(SqlDataReader reader)
    {
        var hd = new HoaDon(
            maHoaDon: reader.GetString(reader.GetOrdinal("MaHoaDon")),
            ngayLap: reader.GetDateTime(reader.GetOrdinal("NgayLap")),
            maKhachHang: reader.GetString(reader.GetOrdinal("MaKhachHang")),
            diaChiGiaoHang: reader.GetString(reader.GetOrdinal("DiaChiGiaoHang")),
            soDienThoaiNhan: reader.GetString(reader.GetOrdinal("SoDienThoaiNhan")),
            phuongThucThanhToan: reader.GetString(reader.GetOrdinal("PhuongThucThanhToan")),
            trangThaiDonHang: reader.GetString(reader.GetOrdinal("TrangThaiDonHang")),
            ghiChu: reader.IsDBNull(reader.GetOrdinal("GhiChu")) ? string.Empty : reader.GetString(reader.GetOrdinal("GhiChu")),
            maNhanVien: reader.IsDBNull(reader.GetOrdinal("MaNhanVien")) ? null : reader.GetString(reader.GetOrdinal("MaNhanVien"))
        )
        {
            TongTienHang = reader.GetDecimal(reader.GetOrdinal("TongTienHang")),
            TienGiamGia = reader.GetDecimal(reader.GetOrdinal("TienGiamGia")),
            TongThanhToan = reader.GetDecimal(reader.GetOrdinal("TongThanhToan"))
        };

        // Gán thông tin đối tượng Khách hàng nếu có
        try
        {
            var ordTenKh = reader.GetOrdinal("TenKhachHang");
            if (!reader.IsDBNull(ordTenKh))
            {
                var tenKh = reader.GetString(ordTenKh);
                var ordSdtKh = reader.GetOrdinal("SdtKhachHang");
                var sdtKh = !reader.IsDBNull(ordSdtKh) ? reader.GetString(ordSdtKh) : hd.SoDienThoaiNhan;

                var ordTenDn = reader.GetOrdinal("TenDangNhapKhachHang");
                var tenDn = !reader.IsDBNull(ordTenDn) ? reader.GetString(ordTenDn) : string.Empty;

                var ordMaDinhDanh = reader.GetOrdinal("MaDinhDanhKhachHang");
                var maKhachHangDinhDanh = !reader.IsDBNull(ordMaDinhDanh) ? reader.GetString(ordMaDinhDanh) : hd.MaKhachHang;

                var ordNgaySinh = reader.GetOrdinal("NgaySinhKhachHang");
                var ngaySinh = !reader.IsDBNull(ordNgaySinh) ? reader.GetDateTime(ordNgaySinh) : DateTime.MinValue;

                hd.KhachHang = new KhachHang(
                    maNguoiDung: hd.MaKhachHang,
                    hoTen: tenKh,
                    soDienThoai: sdtKh,
                    tenDangNhap: tenDn,
                    matKhau: string.Empty,
                    maVaiTro: "KHACHHANG",
                    maKhachHang: maKhachHangDinhDanh,
                    ngaySinh: ngaySinh,
                    trangThai: true
                );
            }
        }
        catch
        {
            // Bỏ qua nếu cột không tồn tại trong tập kết quả của câu query khác
        }

        return hd;
    }

    public void CapNhatKhachHangTheoSoDienThoai(string soDienThoai, string maKhachHangMoi)
    {
        if (string.IsNullOrWhiteSpace(soDienThoai) || string.IsNullOrWhiteSpace(maKhachHangMoi))
        {
            return;
        }

        const string sql = @"
            UPDATE dbo.HoaDon
            SET MaKhachHang = CASE 
                    WHEN EXISTS (SELECT 1 FROM dbo.NguoiDung WHERE MaNguoiDung = @MaKhachHangMoi) THEN @MaKhachHangMoi
                    WHEN EXISTS (SELECT 1 FROM dbo.KhachHang WHERE MaKhachHang = @MaKhachHangMoi) THEN (SELECT TOP 1 MaNguoiDung FROM dbo.KhachHang WHERE MaKhachHang = @MaKhachHangMoi)
                    ELSE @MaKhachHangMoi
                END
            WHERE SoDienThoaiNhan = @SoDienThoai 
              AND (MaKhachHang = '0' OR MaKhachHang = 'KH_0' OR MaKhachHang = 'KH_GUEST_POS');";

        using var conn = _dbHelper.GetConnection();
        using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.Add(new SqlParameter("@SoDienThoai", SqlDbType.VarChar, 20) { Value = soDienThoai.Trim() });
        cmd.Parameters.Add(new SqlParameter("@MaKhachHangMoi", SqlDbType.VarChar, 50) { Value = maKhachHangMoi.Trim() });
        cmd.ExecuteNonQuery();
    }
}
