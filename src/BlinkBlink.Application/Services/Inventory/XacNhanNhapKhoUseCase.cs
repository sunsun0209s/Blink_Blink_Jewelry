using System;
using System.Threading;
using System.Threading.Tasks;
using BlinkBlink.Application.Common.Transactions;
using BlinkBlink.Application.DTOs.Inventory;
using BlinkBlink.Domain.Entities.Inventory;
using BlinkBlink.Domain.Interfaces;

namespace BlinkBlink.Application.Services.Inventory;

/// <summary>
/// Use Case Xác nhận nhập kho (XacNhanNhapKhoUseCase).
/// Xử lý tạo phiếu nhập kho, thêm các dòng chi tiết sản phẩm, tính toán giá trị và cập nhật tồn kho.
/// Khớp 100% với Class Diagram.
/// </summary>
public class XacNhanNhapKhoUseCase
{
    private readonly IPhieuNhapKhoRepository _nhapKhoRepo;
    private readonly ISanPhamRepository _sanPhamRepo;
    private readonly IUnitOfWork _unitOfWork;

    public XacNhanNhapKhoUseCase(IPhieuNhapKhoRepository nhapKhoRepo, ISanPhamRepository sanPhamRepo, IUnitOfWork? unitOfWork = null)
    {
        _nhapKhoRepo = nhapKhoRepo ?? throw new ArgumentNullException(nameof(nhapKhoRepo));
        _sanPhamRepo = sanPhamRepo ?? throw new ArgumentNullException(nameof(sanPhamRepo));
        _unitOfWork = unitOfWork ?? NullUnitOfWork.Instance;
    }

    /// <summary>
    /// Thực thi quy trình lập và xác nhận phiếu nhập kho.
    /// Khớp hàm: + Execute(request: NhapKhoDTO): bool trong Diagram.
    /// </summary>
    /// <param name="request">Thông tin phiếu nhập và danh sách sản phẩm nhập kho</param>
    /// <returns>True nếu lưu phiếu thành công</returns>
    public bool Execute(NhapKhoDTO request)
    {
        if (request == null)
        {
            throw new ArgumentNullException(nameof(request), "Yêu cầu nhập kho không được để trống.");
        }

        var maPhieu = string.IsNullOrWhiteSpace(request.MaPhieuNhap)
            ? $"PNK_{DateTime.Now.Ticks % 1000000:D6}"
            : request.MaPhieuNhap.Trim();

        var phieu = new PhieuNhapKho(
            maPhieuNhap: maPhieu,
            nhaCungCap: request.NhaCungCap?.Trim() ?? string.Empty,
            maNhanVien: request.MaNhanVien?.Trim() ?? string.Empty,
            ngayNhap: DateTime.Now,
            trangThai: "ChoDuyet"
        );

        if (request.DanhSachSanPham != null)
        {
            foreach (var item in request.DanhSachSanPham)
            {
                var chiTiet = new ChiTietNhapKho(
                    maPhieuNhap: maPhieu,
                    maSanPham: item.MaSanPham?.Trim() ?? string.Empty,
                    soLuong: item.SoLuong,
                    giaVonNhap: item.GiaVonNhap,
                    soChungTu: item.SoChungTu?.Trim() ?? string.Empty
                );

                phieu.ThemChiTiet(chiTiet);
            }
        }

        // Xác nhận tính toán tổng tiền và số lượng; chặn lưu nếu phiếu không có chi tiết hợp lệ
        if (!phieu.XacNhanNhapKho())
        {
            return false;
        }

        // Lưu phiếu và danh sách chi tiết ở trạng thái "ChoDuyet" (chưa tác động tồn kho và giá)
        return _nhapKhoRepo.LuuPhieuNhap(phieu);
    }

    /// <summary>
    /// Phê duyệt phiếu nhập kho (dành riêng cho Quản trị viên Admin).
    /// Khi duyệt thành công, hệ thống mới chính thức cộng dồn số lượng tồn kho,
    /// tính toán lại giá nhập bình quân gia quyền và tự động cập nhật lại đơn giá bán theo % lợi nhuận.
    /// </summary>
    /// <param name="maPhieuNhap">Mã phiếu nhập cần duyệt</param>
    /// <param name="maAdmin">Mã nhân sự quản trị duyệt phiếu</param>
    /// <param name="error">Thông báo lỗi nếu không thể duyệt</param>
    /// <returns>True nếu duyệt thành công</returns>
    public bool DuyetPhieuNhap(string maPhieuNhap, string maAdmin, out string error)
    {
        error = string.Empty;
        if (string.IsNullOrWhiteSpace(maPhieuNhap))
        {
            error = "Mã phiếu nhập không hợp lệ.";
            return false;
        }

        var phieu = _nhapKhoRepo.TimTheoId(maPhieuNhap);
        if (phieu == null)
        {
            error = $"Không tìm thấy phiếu nhập kho #{maPhieuNhap}.";
            return false;
        }

        if (!string.Equals(phieu.TrangThai, "ChoDuyet", StringComparison.OrdinalIgnoreCase))
        {
            error = $"Phiếu nhập kho #{maPhieuNhap} không ở trạng thái Chờ duyệt (Trạng thái hiện tại: {phieu.TrangThai}).";
            return false;
        }

        // Lấy toàn bộ phiếu đã duyệt (bao gồm phiếu sắp duyệt) để tính lại tồn kho và giá bình quân
        var allApprovedReceipts = _nhapKhoRepo.LayTatCa()
            .Where(p => string.Equals(p.TrangThai, "DaDuyet", StringComparison.OrdinalIgnoreCase) || p.MaPhieuNhap == maPhieuNhap)
            .ToList();

        _unitOfWork.BeginTransaction();
        try
        {
            // 1. Cập nhật trạng thái phiếu nhập sang "DaDuyet"
            if (!_nhapKhoRepo.DuyetPhieuNhap(maPhieuNhap))
            {
                _unitOfWork.Rollback();
                error = $"Không thể phê duyệt phiếu nhập kho #{maPhieuNhap} trong cơ sở dữ liệu.";
                return false;
            }

            if (phieu.ChiTietNhapKhos != null)
            {
                foreach (var ct in phieu.ChiTietNhapKhos)
                {
                    var sp = _sanPhamRepo.TimTheoId(ct.MaSanPham);
                    if (sp != null)
                    {
                        // Cộng dồn số lượng tồn kho
                        sp.SoLuongTon += ct.SoLuong;
                        if (sp.SoLuongTon > 0 && !string.Equals(sp.TrangThai, "DangBaoHanh", StringComparison.OrdinalIgnoreCase))
                        {
                            sp.TrangThai = "SanSang";
                        }

                        // Tính toán lại giá nhập bình quân gia quyền từ tất cả các phiếu nhập đã duyệt
                        var validDetailsForSp = allApprovedReceipts
                            .SelectMany(r => r.ChiTietNhapKhos ?? Enumerable.Empty<ChiTietNhapKho>())
                            .Where(c => c.MaSanPham == ct.MaSanPham && c.SoLuong > 0)
                            .ToList();

                        if (validDetailsForSp.Count > 0)
                        {
                            var tongGiaTri = validDetailsForSp.Sum(c => c.SoLuong * c.GiaVonNhap);
                            var tongSoLuong = validDetailsForSp.Sum(c => c.SoLuong);
                            if (tongSoLuong > 0)
                            {
                                sp.GiaNhap = Math.Round(tongGiaTri / tongSoLuong, 2);
                            }
                        }

                        // TỰ ĐỘNG CẬP NHẬT GIÁ BÁN THEO TỶ LỆ LỢI NHUẬN:
                        // Giá bán = Giá nhập bình quân * (1 + % Lợi nhuận)
                        sp.GiaBan = sp.TinhGiaBanTheoLoiNhuan();

                        if (!_sanPhamRepo.LuuSanPham(sp))
                        {
                            _unitOfWork.Rollback();
                            error = $"Không thể cập nhật tồn kho sản phẩm [{ct.MaSanPham}] xuống cơ sở dữ liệu.";
                            return false;
                        }
                    }
                }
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

    /// <summary>
    /// Xóa phiếu nhập kho chưa được duyệt (cả nhân viên kho và admin đều dùng được).
    /// </summary>
    /// <param name="maPhieuNhap">Mã phiếu nhập cần xóa</param>
    /// <param name="error">Lỗi nếu thất bại</param>
    /// <returns>True nếu xóa thành công</returns>
    public bool XoaPhieuNhap(string maPhieuNhap, out string error)
    {
        error = string.Empty;
        if (string.IsNullOrWhiteSpace(maPhieuNhap))
        {
            error = "Mã phiếu nhập không hợp lệ.";
            return false;
        }

        var phieu = _nhapKhoRepo.TimTheoId(maPhieuNhap);
        if (phieu == null)
        {
            error = $"Không tìm thấy phiếu nhập kho #{maPhieuNhap}.";
            return false;
        }

        if (!string.Equals(phieu.TrangThai, "ChoDuyet", StringComparison.OrdinalIgnoreCase))
        {
            error = "Chỉ được phép xóa phiếu nhập kho chưa được phê duyệt (trạng thái Chờ duyệt).";
            return false;
        }

        if (!_nhapKhoRepo.XoaPhieuNhap(maPhieuNhap))
        {
            error = $"Không thể xóa phiếu nhập kho #{maPhieuNhap} khỏi cơ sở dữ liệu.";
            return false;
        }

        return true;
    }

    /// <summary>
    /// Vô hiệu hóa / Hủy phiếu nhập kho (dành riêng cho Quản trị viên Admin).
    /// Điều kiện ràng buộc: Khi tồn kho trừ đi số lượng của phiếu nhập đó,
    /// tồn kho của bất kỳ sản phẩm nào trong phiếu sau khi trừ KHÔNG ĐƯỢC ÂM (< 0).
    /// </summary>
    /// <param name="maPhieuNhap">Mã phiếu nhập cần hủy</param>
    /// <param name="maAdmin">Mã tài khoản quản trị viên thực hiện</param>
    /// <param name="error">Thông điệp lỗi nếu thất bại</param>
    /// <returns>True nếu hủy thành công</returns>
    public bool VoHieuHoaPhieuNhap(string maPhieuNhap, string maAdmin, out string error)
    {
        error = string.Empty;
        if (string.IsNullOrWhiteSpace(maPhieuNhap))
        {
            error = "Mã phiếu nhập không hợp lệ.";
            return false;
        }

        var phieu = _nhapKhoRepo.TimTheoId(maPhieuNhap);
        if (phieu == null)
        {
            error = $"Không tìm thấy phiếu nhập kho #{maPhieuNhap}.";
            return false;
        }

        if (string.Equals(phieu.TrangThai, "DaHuy", StringComparison.OrdinalIgnoreCase))
        {
            error = $"Phiếu nhập kho #{maPhieuNhap} đã bị hủy trước đó.";
            return false;
        }

        // Nếu phiếu chưa duyệt (ChoDuyet) mà hủy thì chỉ cần đổi trạng thái sang DaHuy
        if (string.Equals(phieu.TrangThai, "ChoDuyet", StringComparison.OrdinalIgnoreCase))
        {
            if (!_nhapKhoRepo.VoHieuHoaPhieuNhap(maPhieuNhap))
            {
                error = $"Không thể hủy phiếu nhập kho #{maPhieuNhap} trong cơ sở dữ liệu.";
                return false;
            }

            return true;
        }

        // ĐỐI VỚI PHIẾU ĐÃ DUYỆT (DaDuyet): KIỂM TRA ĐIỀU KIỆN TỒN KHO SAU TRỪ KHÔNG ĐƯỢC ÂM
        if (phieu.ChiTietNhapKhos != null)
        {
            foreach (var ct in phieu.ChiTietNhapKhos)
            {
                var sp = _sanPhamRepo.TimTheoId(ct.MaSanPham);
                var tonKhoHienTai = sp?.SoLuongTon ?? 0;
                if (tonKhoHienTai - ct.SoLuong < 0)
                {
                    error = $"Không thể hủy phiếu nhập: Sản phẩm [{ct.MaSanPham}] '{sp?.TenSanPham}' hiện chỉ còn tồn {tonKhoHienTai}, nếu trừ {ct.SoLuong} sẽ bị âm ({tonKhoHienTai - ct.SoLuong}).";
                    return false;
                }
            }
        }

        // Lấy danh sách phiếu đã duyệt còn lại trước khi mở Transaction
        var allApprovedReceipts = _nhapKhoRepo.LayTatCa()
            .Where(p => string.Equals(p.TrangThai, "DaDuyet", StringComparison.OrdinalIgnoreCase) && p.MaPhieuNhap != maPhieuNhap)
            .ToList();

        _unitOfWork.BeginTransaction();
        try
        {
            // 1. Đánh dấu hủy phiếu trong cơ sở dữ liệu
            if (!_nhapKhoRepo.VoHieuHoaPhieuNhap(maPhieuNhap))
            {
                _unitOfWork.Rollback();
                error = $"Không thể hủy phiếu nhập kho #{maPhieuNhap} trong cơ sở dữ liệu.";
                return false;
            }

            // 2. Cập nhật hoàn trừ tồn kho và tính lại giá vốn cho các sản phẩm trong phiếu
            if (phieu.ChiTietNhapKhos != null)
            {
                foreach (var ct in phieu.ChiTietNhapKhos)
                {
                    var sp = _sanPhamRepo.TimTheoId(ct.MaSanPham);
                    if (sp != null)
                    {
                        // Trừ số lượng tồn kho tương ứng với đợt nhập bị hủy
                        sp.SoLuongTon = Math.Max(0, sp.SoLuongTon - ct.SoLuong);
                        if (sp.SoLuongTon <= 0 && !string.Equals(sp.TrangThai, "DangBaoHanh", StringComparison.OrdinalIgnoreCase))
                        {
                            sp.TrangThai = "HetHang";
                        }

                        // Tính lại giá nhập bình quân theo các phiếu nhập đã duyệt còn lại
                        var validDetailsForSp = allApprovedReceipts
                            .SelectMany(r => r.ChiTietNhapKhos ?? Enumerable.Empty<ChiTietNhapKho>())
                            .Where(c => c.MaSanPham == ct.MaSanPham && c.SoLuong > 0)
                            .ToList();

                        if (validDetailsForSp.Count > 0)
                        {
                            var tongGiaTriConLai = validDetailsForSp.Sum(c => c.SoLuong * c.GiaVonNhap);
                            var tongSoLuongConLai = validDetailsForSp.Sum(c => c.SoLuong);
                            if (tongSoLuongConLai > 0)
                            {
                                sp.GiaNhap = Math.Round(tongGiaTriConLai / tongSoLuongConLai, 2);
                            }
                        }
                        else
                        {
                            // Hoàn nguyên giá vốn khi không còn phiếu nhập đã duyệt nào khác trong CSDL:
                            // Áp dụng công thức đảo bình quân gia quyền: (Tổng giá trị trước hủy - Giá trị lô nhập hủy) / Tồn kho còn lại
                            var tonTruocHuy = sp.SoLuongTon + ct.SoLuong;
                            var tongTienConLai = (tonTruocHuy * sp.GiaNhap) - (ct.SoLuong * ct.GiaVonNhap);
                            if (sp.SoLuongTon > 0 && tongTienConLai > 0)
                            {
                                sp.GiaNhap = Math.Round(tongTienConLai / sp.SoLuongTon, 2);
                            }
                            else
                            {
                                sp.GiaNhap = 0;
                            }
                        }

                        // TỰ ĐỘNG CẬP NHẬT LẠI GIÁ BÁN THEO TỶ LỆ LỢI NHUẬN:
                        // Giá bán = Giá nhập bình quân * (1 + % Lợi nhuận) nếu giá nhập > 0; nếu giá nhập = 0 thì giá bán hoàn nguyên về 0
                        sp.GiaBan = sp.GiaNhap > 0 ? sp.TinhGiaBanTheoLoiNhuan() : 0;

                        if (!_sanPhamRepo.LuuSanPham(sp))
                        {
                            _unitOfWork.Rollback();
                            error = $"Không thể hoàn trừ tồn kho sản phẩm [{ct.MaSanPham}] xuống cơ sở dữ liệu.";
                            return false;
                        }
                    }
                }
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

    // =========================================================================
    // MỞ RỘNG BẤT ĐỒNG BỘ CHUẨN CLEAN ARCHITECTURE .NET 8 LTS
    // =========================================================================

    public async Task<bool> ExecuteAsync(NhapKhoDTO request, CancellationToken cancellationToken = default)
    {
        if (request == null)
        {
            throw new ArgumentNullException(nameof(request), "Yêu cầu nhập kho không được để trống.");
        }

        var maPhieu = string.IsNullOrWhiteSpace(request.MaPhieuNhap)
            ? $"PNK_{DateTime.Now.Ticks % 1000000:D6}"
            : request.MaPhieuNhap.Trim();

        var phieu = new PhieuNhapKho(
            maPhieuNhap: maPhieu,
            nhaCungCap: request.NhaCungCap?.Trim() ?? string.Empty,
            maNhanVien: request.MaNhanVien?.Trim() ?? string.Empty,
            ngayNhap: DateTime.Now
        );

        if (request.DanhSachSanPham != null)
        {
            foreach (var item in request.DanhSachSanPham)
            {
                var chiTiet = new ChiTietNhapKho(
                    maPhieuNhap: maPhieu,
                    maSanPham: item.MaSanPham?.Trim() ?? string.Empty,
                    soLuong: item.SoLuong,
                    giaVonNhap: item.GiaVonNhap,
                    soChungTu: item.SoChungTu?.Trim() ?? string.Empty
                );

                phieu.ThemChiTiet(chiTiet);
            }
        }

        phieu.XacNhanNhapKho();
        return await _nhapKhoRepo.LuuPhieuNhapAsync(phieu, cancellationToken);
    }
}
