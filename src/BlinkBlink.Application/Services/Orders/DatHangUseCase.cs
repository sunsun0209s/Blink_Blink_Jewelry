using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using BlinkBlink.Application.Common;
using BlinkBlink.Application.Common.Transactions;
using BlinkBlink.Application.DTOs.Orders;
using BlinkBlink.Domain.Entities.Orders;
using BlinkBlink.Domain.Exceptions;
using BlinkBlink.Domain.Interfaces;

namespace BlinkBlink.Application.Services.Orders;

/// <summary>
/// Trường hợp sử dụng Đặt hàng trực tuyến (DatHangUseCase) dành cho khách hàng.
/// Chuyển đổi giỏ hàng hiện tại thành hóa đơn bán hàng và làm sạch giỏ hàng.
/// Khớp 100% với Class Diagram kỹ thuật và XML sơ đồ phân hệ bán hàng.
/// </summary>
public class DatHangUseCase
{
    private readonly IHoaDonRepository _hoaDonRepo;
    private readonly IGioHangRepository _gioHangRepo;
    private readonly ISanPhamRepository _sanPhamRepo;
    private readonly IUnitOfWork _unitOfWork;

    public DatHangUseCase(
        IHoaDonRepository hoaDonRepo,
        IGioHangRepository gioHangRepo,
        ISanPhamRepository sanPhamRepo,
        IUnitOfWork? unitOfWork = null)
    {
        _hoaDonRepo = hoaDonRepo ?? throw new ArgumentNullException(nameof(hoaDonRepo));
        _gioHangRepo = gioHangRepo ?? throw new ArgumentNullException(nameof(gioHangRepo));
        _sanPhamRepo = sanPhamRepo ?? throw new ArgumentNullException(nameof(sanPhamRepo));
        _unitOfWork = unitOfWork ?? NullUnitOfWork.Instance;
    }

    /// <summary>
    /// Thực hiện tiếp nhận và tạo đơn đặt hàng từ giỏ hàng hiện tại (đồng bộ).
    /// Khớp phương thức: + Execute(request: DatHangDTO): bool trong Diagram.
    /// </summary>
    /// <param name="request">Thông tin giao nhận và thanh toán của khách hàng</param>
    /// <returns>True nếu đặt hàng thành công, False nếu giỏ hàng rỗng hoặc thông tin không hợp lệ</returns>
    public bool Execute(DatHangDTO request)
    {
        return ExecuteAsync(request).GetAwaiter().GetResult();
    }

    /// <summary>
    /// Thực hiện tiếp nhận và tạo đơn đặt hàng từ giỏ hàng hiện tại (bất đồng bộ).
    /// </summary>
    /// <param name="request">Thông tin giao nhận và thanh toán của khách hàng</param>
    /// <param name="cancellationToken">Mã token theo dõi hủy tác vụ</param>
    /// <returns>True nếu tạo hóa đơn thành công và làm sạch giỏ hàng, False nếu dữ liệu không hợp lệ</returns>
    public async Task<bool> ExecuteAsync(DatHangDTO request, CancellationToken cancellationToken = default)
    {
        var result = await ExecuteWithResultAsync(request, cancellationToken);
        return result.IsSuccess;
    }

    /// <summary>
    /// Thực hiện tiếp nhận đơn hàng và trả về kết quả chuẩn hóa kèm mã lỗi chi tiết.
    /// </summary>
    /// <param name="request">Thông tin giao nhận và thanh toán của khách hàng</param>
    /// <param name="cancellationToken">Mã token theo dõi hủy tác vụ</param>
    /// <returns>AppResult chứa mã hóa đơn mới hoặc mã lỗi nghiệp vụ cụ thể</returns>
    public async Task<AppResult<string>> ExecuteWithResultAsync(DatHangDTO request, CancellationToken cancellationToken = default)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.MaKhachHang))
        {
            return AppResult<string>.Failure(ErrorCodes.InvalidInput, "Thông tin khách hàng đặt hàng không hợp lệ.");
        }

        // Kiểm tra thông tin liên lạc bắt buộc để đảm bảo giao nhận trang sức giá trị cao chính xác
        if (string.IsNullOrWhiteSpace(request.DiaChiGiaoHang) || string.IsNullOrWhiteSpace(request.SoDienThoaiNhan))
        {
            return AppResult<string>.Failure(ErrorCodes.InvalidInput, "Vui lòng điền đầy đủ địa chỉ giao hàng và số điện thoại nhận hàng.");
        }

        var gioHang = await _gioHangRepo.LayGioHangAsync(request.MaKhachHang, cancellationToken);
        if (gioHang == null || gioHang.DanhSachSanPham == null || gioHang.DanhSachSanPham.Count == 0)
        {
            return AppResult<string>.Failure(ErrorCodes.CartEmpty, "Giỏ hàng hiện đang trống, không thể tạo đơn hàng.");
        }

        // Sinh mã hóa đơn duy nhất kết hợp chuẩn hệ thống HD_ONLINE_, dấu thời gian và số ngẫu nhiên
        var maHoaDon = $"HD_ONLINE_{DateTime.Now:yyyyMMddHHmmss}{Random.Shared.Next(100, 999)}";

        var hoaDon = new HoaDon(
            maHoaDon: maHoaDon,
            ngayLap: DateTime.Now,
            maKhachHang: request.MaKhachHang,
            diaChiGiaoHang: request.DiaChiGiaoHang.Trim(),
            soDienThoaiNhan: request.SoDienThoaiNhan.Trim(),
            phuongThucThanhToan: string.IsNullOrWhiteSpace(request.PhuongThucThanhToan) ? "COD" : request.PhuongThucThanhToan.Trim(),
            trangThaiDonHang: "ChoDuyet",
            ghiChu: request.GhiChu ?? string.Empty
        );

        // Lưu danh sách sản phẩm cần trừ tồn kho sau khi lưu hóa đơn thành công
        var sanPhamsCanTruTon = new System.Collections.Generic.List<(Domain.Entities.Catalog.SanPhamTrangSuc SanPham, int SoLuongMua)>();

        // Chuyển từng món trong giỏ sang chi tiết hóa đơn, bảo đảm lấy đơn giá niêm yết hiện thời
        foreach (var item in gioHang.DanhSachSanPham)
        {
            var sp = await _sanPhamRepo.TimTheoIdAsync(item.MaSanPham, cancellationToken);
            if (sp == null || !sp.KiemTraTonKho() || sp.SoLuongTon < item.SoLuongSanPham)
            {
                // Ngăn chặn tạo đơn nếu có sản phẩm đã hết hàng hoặc không đủ tồn kho
                return AppResult<string>.Failure(
                    ErrorCodes.OutOfStock,
                    $"Sản phẩm '{sp?.TenSanPham ?? item.MaSanPham}' hiện không đủ tồn kho hoặc đã ngừng bán.");
            }

            sanPhamsCanTruTon.Add((sp, item.SoLuongSanPham));

            var chiTiet = new ChiTietHoaDon(
                soHoaDon: maHoaDon,
                maSanPham: item.MaSanPham,
                donGia: sp.GiaBan,
                soLuong: item.SoLuongSanPham,
                phanTramGiamGia: sp.PhanTramGiamGia
            );

            hoaDon.ChiTietHoaDons.Add(chiTiet);
        }

        // Tính tổng tiền đơn hàng trước khi lưu trữ
        hoaDon.TinhTongTien();

        _unitOfWork.BeginTransaction();
        try
        {
            // Lưu đơn hàng mới vào cơ sở dữ liệu
            var saved = await _hoaDonRepo.LuuHoaDonAsync(hoaDon, cancellationToken);
            if (!saved)
            {
                _unitOfWork.Rollback();
                return AppResult<string>.Failure(ErrorCodes.DatabaseQueryError, "Không thể lưu hóa đơn vào cơ sở dữ liệu. Vui lòng thử lại sau.");
            }

            // Trừ tồn kho giữ chỗ sau khi đã lưu hóa đơn thành công
            foreach (var (sp, soLuongMua) in sanPhamsCanTruTon)
            {
                sp.SoLuongTon = Math.Max(0, sp.SoLuongTon - soLuongMua);
                if (sp.SoLuongTon <= 0)
                {
                    sp.CapNhatTrangThai("HetHang");
                }
                var spSaved = await _sanPhamRepo.LuuSanPhamAsync(sp, cancellationToken);
                if (!spSaved)
                {
                    _unitOfWork.Rollback();
                    return AppResult<string>.Failure(ErrorCodes.DatabaseQueryError, "Không thể cập nhật tồn kho sản phẩm. Vui lòng thử lại sau.");
                }
            }

            // Làm sạch giỏ hàng của khách sau khi đã chuyển thành công thành hóa đơn
            gioHang.DonDepGioHang();
            var cartUpdated = await _gioHangRepo.CapNhatGioHangAsync(gioHang, cancellationToken);
            if (!cartUpdated)
            {
                _unitOfWork.Rollback();
                return AppResult<string>.Failure(ErrorCodes.DatabaseQueryError, "Đã lưu hóa đơn nhưng không thể làm sạch giỏ hàng trong cơ sở dữ liệu.");
            }

            _unitOfWork.Commit();
            return AppResult<string>.Success(maHoaDon, "Đặt hàng thành công.");
        }
        catch
        {
            _unitOfWork.Rollback();
            throw;
        }
    }
}
