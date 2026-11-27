using System;
using System.Threading;
using System.Threading.Tasks;
using BlinkBlink.Application.Common.Transactions;
using BlinkBlink.Domain.Entities.Orders;
using BlinkBlink.Domain.Interfaces;

namespace BlinkBlink.Application.Services.Orders;

/// <summary>
/// Trường hợp sử dụng Xử lý đơn hàng (XuLyDonHangUseCase) dành cho Nhân viên / Quản trị viên.
/// Thực hiện các nghiệp vụ: Phê duyệt đơn, Chuyển trạng thái giao vận và Hủy đơn.
/// Khớp 100% với Class Diagram kỹ thuật và XML sơ đồ phân hệ bán hàng.
/// </summary>
public class XuLyDonHangUseCase
{
    private readonly IHoaDonRepository _hoaDonRepo;
    private readonly ISanPhamRepository _sanPhamRepo;
    private readonly IUnitOfWork _unitOfWork;

    public XuLyDonHangUseCase(
        IHoaDonRepository hoaDonRepo,
        ISanPhamRepository sanPhamRepo,
        IUnitOfWork? unitOfWork = null)
    {
        _hoaDonRepo = hoaDonRepo ?? throw new ArgumentNullException(nameof(hoaDonRepo));
        _sanPhamRepo = sanPhamRepo ?? throw new ArgumentNullException(nameof(sanPhamRepo));
        _unitOfWork = unitOfWork ?? NullUnitOfWork.Instance;
    }

    /// <summary>
    /// Phê duyệt đơn đặt hàng online của khách hàng (đồng bộ).
    /// Khớp phương thức: + DuyetDonHang(maHoaDon: string, maNhanVien: string): bool trong Diagram.
    /// </summary>
    /// <param name="maHoaDon">Mã hóa đơn cần duyệt</param>
    /// <param name="maNhanVien">Mã nhân viên duyệt đơn</param>
    /// <returns>True nếu duyệt thành công, False nếu hóa đơn không tồn tại hoặc đã xử lý</returns>
    public bool DuyetDonHang(string maHoaDon, string maNhanVien)
    {
        return DuyetDonHang(maHoaDon, maNhanVien, out _);
    }

    /// <summary>
    /// Phê duyệt đơn đặt hàng online của khách hàng có thông báo lỗi chi tiết (đồng bộ).
    /// </summary>
    /// <param name="maHoaDon">Mã hóa đơn cần duyệt</param>
    /// <param name="maNhanVien">Mã nhân viên duyệt đơn</param>
    /// <param name="error">Thông báo lỗi nếu duyệt thất bại</param>
    /// <returns>True nếu duyệt thành công</returns>
    public bool DuyetDonHang(string maHoaDon, string maNhanVien, out string error)
    {
        error = string.Empty;
        if (string.IsNullOrWhiteSpace(maHoaDon) || string.IsNullOrWhiteSpace(maNhanVien))
        {
            error = "Mã hóa đơn hoặc mã nhân viên không hợp lệ.";
            return false;
        }

        var hoaDon = _hoaDonRepo.TimTheoMa(maHoaDon);
        if (hoaDon == null)
        {
            error = $"Không tìm thấy đơn hàng #{maHoaDon}.";
            return false;
        }

        if (!string.Equals(hoaDon.TrangThaiDonHang, "ChoDuyet", StringComparison.OrdinalIgnoreCase))
        {
            error = $"Đơn hàng #{maHoaDon} không ở trạng thái Chờ duyệt (hiện tại: {hoaDon.TrangThaiDonHang}).";
            return false;
        }

        // Tồn kho đã được giữ chỗ và trừ tự động ngay từ thời điểm khách hàng đặt đơn trên Web.
        // Khi Admin duyệt đơn, chuyển trạng thái đơn hàng sang Đang đóng gói (DangDongGoi) và gán nhân viên duyệt.
        hoaDon.CapNhatTrangThai("DangDongGoi", maNhanVien);
        var saved = _hoaDonRepo.CapNhatHoaDon(hoaDon);
        if (!saved)
        {
            error = $"Không thể cập nhật trạng thái đơn hàng #{maHoaDon} vào cơ sở dữ liệu.";
            return false;
        }

        return true;
    }

    /// <summary>
    /// Phê duyệt đơn đặt hàng online của khách hàng (bất đồng bộ).
    /// </summary>
    /// <param name="maHoaDon">Mã hóa đơn cần duyệt</param>
    /// <param name="maNhanVien">Mã nhân viên duyệt đơn</param>
    /// <param name="cancellationToken">Mã token theo dõi hủy tác vụ</param>
    /// <returns>True nếu duyệt thành công, False nếu dữ liệu không hợp lệ</returns>
    public async Task<bool> DuyetDonHangAsync(string maHoaDon, string maNhanVien, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(maHoaDon) || string.IsNullOrWhiteSpace(maNhanVien))
        {
            return false;
        }

        var hoaDon = await _hoaDonRepo.TimTheoMaAsync(maHoaDon, cancellationToken);
        if (hoaDon == null)
        {
            return false;
        }

        // Chỉ duyệt các đơn đang ở trạng thái chờ duyệt
        if (!string.Equals(hoaDon.TrangThaiDonHang, "ChoDuyet", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        hoaDon.CapNhatTrangThai("DangDongGoi", maNhanVien);
        return await _hoaDonRepo.CapNhatHoaDonAsync(hoaDon, cancellationToken);
    }

    /// <summary>
    /// Cập nhật tiến độ giao vận hoặc trạng thái đơn hàng (đồng bộ).
    /// Khớp phương thức: + CapNhatTrangThai(maHoaDon: string, trangThaiMoi: string, maNhanVien: string): bool trong Diagram.
    /// </summary>
    /// <param name="maHoaDon">Mã hóa đơn</param>
    /// <param name="trangThaiMoi">Trạng thái mới: DangDongGoi, DangGiao, DaGiao, DaHuy</param>
    /// <param name="maNhanVien">Mã nhân viên cập nhật</param>
    /// <returns>True nếu cập nhật thành công, False nếu không tìm thấy đơn</returns>
    public bool CapNhatTrangThai(string maHoaDon, string trangThaiMoi, string maNhanVien)
    {
        return CapNhatTrangThaiAsync(maHoaDon, trangThaiMoi, maNhanVien).GetAwaiter().GetResult();
    }

    /// <summary>
    /// Cập nhật tiến độ giao vận hoặc trạng thái đơn hàng (bất đồng bộ).
    /// </summary>
    /// <param name="maHoaDon">Mã hóa đơn</param>
    /// <param name="trangThaiMoi">Trạng thái mới: DangDongGoi, DangGiao, DaGiao, DaHuy</param>
    /// <param name="maNhanVien">Mã nhân viên cập nhật</param>
    /// <param name="cancellationToken">Mã token theo dõi hủy tác vụ</param>
    /// <returns>True nếu cập nhật thành công, False nếu không tìm thấy đơn</returns>
    public async Task<bool> CapNhatTrangThaiAsync(string maHoaDon, string trangThaiMoi, string maNhanVien, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(maHoaDon) || string.IsNullOrWhiteSpace(trangThaiMoi))
        {
            return false;
        }

        var hoaDon = await _hoaDonRepo.TimTheoMaAsync(maHoaDon, cancellationToken);
        if (hoaDon == null)
        {
            return false;
        }

        // Nếu trạng thái mới là hủy đơn, điều hướng về quy trình hủy để xử lý hoàn kho
        if (string.Equals(trangThaiMoi, "DaHuy", StringComparison.OrdinalIgnoreCase))
        {
            return await HuyDonHangAsync(maHoaDon, cancellationToken);
        }

        var success = hoaDon.CapNhatTrangThai(trangThaiMoi, maNhanVien);
        if (!success)
        {
            return false;
        }

        return await _hoaDonRepo.CapNhatHoaDonAsync(hoaDon, cancellationToken);
    }

    /// <summary>
    /// Hủy đơn đặt hàng và hoàn trả trạng thái sản phẩm về sẵn sàng (đồng bộ).
    /// Khớp phương thức: + HuyDonHang(maHoaDon: string): bool trong Diagram.
    /// </summary>
    /// <param name="maHoaDon">Mã hóa đơn cần hủy</param>
    /// <returns>True nếu hủy thành công, False nếu đơn không tồn tại hoặc đã giao</returns>
    public bool HuyDonHang(string maHoaDon)
    {
        return HuyDonHangAsync(maHoaDon).GetAwaiter().GetResult();
    }

    /// <summary>
    /// Hủy đơn đặt hàng và hoàn trả trạng thái sản phẩm về sẵn sàng (bất đồng bộ).
    /// </summary>
    /// <param name="maHoaDon">Mã hóa đơn cần hủy</param>
    /// <param name="cancellationToken">Mã token theo dõi hủy tác vụ</param>
    /// <returns>True nếu hủy thành công, False nếu đơn không tồn tại hoặc đã hoàn tất</returns>
    public async Task<bool> HuyDonHangAsync(string maHoaDon, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(maHoaDon))
        {
            return false;
        }

        var hoaDon = await _hoaDonRepo.TimTheoMaAsync(maHoaDon, cancellationToken);
        if (hoaDon == null)
        {
            return false;
        }

        return await HoanTatHuyHoaDonAsync(hoaDon, cancellationToken);
    }

    /// <summary>
    /// Hủy đơn đặt hàng dành cho khách hàng trực tuyến (chỉ cho phép khi đơn thuộc về khách và đang ở trạng thái Chờ duyệt).
    /// </summary>
    /// <param name="maHoaDon">Mã hóa đơn cần hủy</param>
    /// <param name="maKhachHang">Mã khách hàng yêu cầu hủy</param>
    /// <param name="cancellationToken">Mã token theo dõi hủy tác vụ</param>
    /// <param name="maNguoiDung">Mã người dùng liên kết với khách hàng (nếu có)</param>
    /// <returns>Cặp kết quả (Success, Message)</returns>
    public async Task<(bool Success, string Message)> HuyDonHangChoKhachAsync(
        string maHoaDon,
        string maKhachHang,
        CancellationToken cancellationToken = default,
        string? maNguoiDung = null)
    {
        if (string.IsNullOrWhiteSpace(maHoaDon) || string.IsNullOrWhiteSpace(maKhachHang))
        {
            return (false, "Mã hóa đơn hoặc mã khách hàng không hợp lệ.");
        }

        var hoaDon = await _hoaDonRepo.TimTheoMaAsync(maHoaDon.Trim(), cancellationToken);
        if (hoaDon == null)
        {
            return (false, "Không tìm thấy đơn hàng.");
        }

        var isOwner = string.Equals(hoaDon.MaKhachHang, maKhachHang.Trim(), StringComparison.OrdinalIgnoreCase)
            || (!string.IsNullOrWhiteSpace(maNguoiDung) && string.Equals(hoaDon.MaKhachHang, maNguoiDung.Trim(), StringComparison.OrdinalIgnoreCase));
        if (!isOwner)
        {
            return (false, "Bạn không có quyền hủy đơn hàng này.");
        }

        if (!string.Equals(hoaDon.TrangThaiDonHang, "ChoDuyet", StringComparison.OrdinalIgnoreCase))
        {
            return (false, "Chỉ có thể hủy đơn hàng khi đơn đang ở trạng thái Chờ duyệt.");
        }

        var ok = await HoanTatHuyHoaDonAsync(hoaDon, cancellationToken);
        return ok
            ? (true, "Hủy đơn hàng thành công.")
            : (false, "Không thể hủy đơn hàng.");
    }

    private async Task<bool> HoanTatHuyHoaDonAsync(HoaDon hoaDon, CancellationToken cancellationToken)
    {
        var success = hoaDon.HuyHoaDon();
        if (!success)
        {
            return false;
        }

        // Hoàn lại số lượng tồn kho và trạng thái sẵn sàng cho các món trang sức của đơn hủy trong 1 Transaction
        _unitOfWork.BeginTransaction();
        try
        {
            if (hoaDon.ChiTietHoaDons != null)
            {
                foreach (var item in hoaDon.ChiTietHoaDons)
                {
                    var sp = await _sanPhamRepo.TimTheoIdAsync(item.MaSanPham, cancellationToken);
                    if (sp != null)
                    {
                        sp.SoLuongTon += item.SoLuong;
                        if (sp.SoLuongTon > 0 && (string.Equals(sp.TrangThai, "HetHang", StringComparison.OrdinalIgnoreCase) || string.Equals(sp.TrangThai, "DaBan", StringComparison.OrdinalIgnoreCase)))
                        {
                            sp.CapNhatTrangThai("SanSang");
                        }

                        var spSaved = await _sanPhamRepo.LuuSanPhamAsync(sp, cancellationToken);
                        if (!spSaved)
                        {
                            _unitOfWork.Rollback();
                            return false;
                        }
                    }
                }
            }

            var hdSaved = await _hoaDonRepo.CapNhatHoaDonAsync(hoaDon, cancellationToken);
            if (!hdSaved)
            {
                _unitOfWork.Rollback();
                return false;
            }

            _unitOfWork.Commit();
            return true;
        }
        catch
        {
            _unitOfWork.Rollback();
            throw;
        }
    }
}
