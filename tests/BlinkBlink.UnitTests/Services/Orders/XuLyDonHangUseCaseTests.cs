using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using BlinkBlink.Application.Services.Orders;
using BlinkBlink.Domain.Entities.Catalog;
using BlinkBlink.Domain.Entities.Orders;
using BlinkBlink.Domain.Interfaces;
using Xunit;

namespace BlinkBlink.UnitTests.Services.Orders;

public class XuLyDonHangUseCaseTests
{
    private class FakeHoaDonRepository : IHoaDonRepository
    {
        public readonly Dictionary<string, HoaDon> Data = new();

        public bool LuuHoaDon(HoaDon hd)
        {
            Data[hd.MaHoaDon] = hd;
            return true;
        }

        public Task<bool> LuuHoaDonAsync(HoaDon hd, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(LuuHoaDon(hd));
        }

        public HoaDon? TimTheoMa(string maHoaDon)
        {
            return Data.TryGetValue(maHoaDon, out var hd) ? hd : null;
        }

        public Task<HoaDon?> TimTheoMaAsync(string maHoaDon, CancellationToken cancellationToken = default)
        {
            Data.TryGetValue(maHoaDon, out var hd);
            return Task.FromResult(hd);
        }

        public List<HoaDon> LayTheoKhachHang(string maKH)
        {
            return Data.Values.Where(h => h.MaKhachHang == maKH).ToList();
        }

        public Task<List<HoaDon>> LayTheoKhachHangAsync(string maKH, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(Data.Values.Where(h => h.MaKhachHang == maKH).ToList());
        }

        public List<HoaDon> LayDanhSachDonHang()
        {
            return Data.Values.ToList();
        }

        public Task<List<HoaDon>> LayDanhSachDonHangAsync(CancellationToken cancellationToken = default)
        {
            return Task.FromResult(Data.Values.ToList());
        }

        public bool ForceUpdateFail { get; set; }

        public bool CapNhatHoaDon(HoaDon hd)
        {
            if (ForceUpdateFail) return false;
            Data[hd.MaHoaDon] = hd;
            return true;
        }

        public Task<bool> CapNhatHoaDonAsync(HoaDon hd, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(CapNhatHoaDon(hd));
        }

        public void CapNhatKhachHangTheoSoDienThoai(string soDienThoai, string maKhachHangMoi) { }
    }

    private class FakeSanPhamRepository : ISanPhamRepository
    {
        public readonly Dictionary<string, SanPhamTrangSuc> Data = new();

        public bool LuuSanPham(SanPhamTrangSuc sp)
        {
            Data[sp.MaSanPham] = sp;
            return true;
        }

        public Task<bool> LuuSanPhamAsync(SanPhamTrangSuc sp, CancellationToken cancellationToken = default)
        {
            Data[sp.MaSanPham] = sp;
            return Task.FromResult(true);
        }

        public SanPhamTrangSuc? TimTheoId(string maSanPham)
        {
            return Data.TryGetValue(maSanPham, out var sp) ? sp : null;
        }

        public Task<SanPhamTrangSuc?> TimTheoIdAsync(string maSanPham, CancellationToken cancellationToken = default)
        {
            Data.TryGetValue(maSanPham, out var sp);
            return Task.FromResult(sp);
        }

        public List<SanPhamTrangSuc> LayTatCa() => new List<SanPhamTrangSuc>(Data.Values);
        public List<SanPhamTrangSuc> LayTheoNhom(string maNhom) => Data.Values.Where(s => s.MaNhom == maNhom).ToList();
        public Task<List<SanPhamTrangSuc>> LayTatCaAsync(CancellationToken cancellationToken = default) => Task.FromResult(LayTatCa());
        public Task<List<SanPhamTrangSuc>> LayTheoNhomAsync(string maNhom, CancellationToken cancellationToken = default) => Task.FromResult(LayTheoNhom(maNhom));

        public bool KiemTraPhatSinhGiaoDich(string maSanPham, out string lyDo)
        {
            lyDo = string.Empty;
            return false;
        }

        public bool XoaSanPham(string maSanPham) => Data.Remove(maSanPham);

        public Task<(bool CoGiaoDich, string LyDo)> KiemTraPhatSinhGiaoDichAsync(string maSanPham, CancellationToken cancellationToken = default)
        {
            var hasTx = KiemTraPhatSinhGiaoDich(maSanPham, out var lyDo);
            return Task.FromResult((hasTx, lyDo));
        }

        public Task<bool> XoaSanPhamAsync(string maSanPham, CancellationToken cancellationToken = default) => Task.FromResult(XoaSanPham(maSanPham));
    }

    [Fact]
    public async Task DuyetDonHang_ThanhCong_ChuyenSangDangDongGoi()
    {
        // Sắp đặt: Đơn hàng ở trạng thái Chờ duyệt
        var hoaDonRepo = new FakeHoaDonRepository();
        var sanPhamRepo = new FakeSanPhamRepository();

        var sp = new SanPhamTrangSuc("SP01", "Vòng tay thạch anh", "DM01", "Vàng hồng", "16cm", 5000000m, 9000000m, "SanSang");
        sanPhamRepo.Data[sp.MaSanPham] = sp;

        var hd = new HoaDon("HD100", DateTime.UtcNow, "KH01", "123 Lê Lợi", "0909123456", "COD", "ChoDuyet");
        hd.ChiTietHoaDons.Add(new ChiTietHoaDon("HD100", "SP01", 9000000m, 1));
        hd.TinhTongTien();
        hoaDonRepo.Data[hd.MaHoaDon] = hd;

        var useCase = new XuLyDonHangUseCase(hoaDonRepo, sanPhamRepo);

        // Thực thi
        var result = await useCase.DuyetDonHangAsync("HD100", "NV001");

        // Kiểm tra: Đơn hàng chuyển sang Đang đóng gói và gán đúng mã nhân viên duyệt
        Assert.True(result);
        Assert.Equal("DangDongGoi", hd.TrangThaiDonHang);
        Assert.Equal("NV001", hd.MaNhanVien);
    }

    [Fact]
    public void DuyetDonHang_ThatBai_KhiDonHangKhongOTrangThaiChoDuyet()
    {
        // Sắp đặt: Đơn hàng đang ở trạng thái DangGiao, không thể duyệt lại
        var hoaDonRepo = new FakeHoaDonRepository();
        var sanPhamRepo = new FakeSanPhamRepository();

        var hd = new HoaDon("HD100", DateTime.UtcNow, "KH01", "123 Lê Lợi", "0909123456", "COD", "DangGiao", maNhanVien: "NV001");
        hoaDonRepo.Data[hd.MaHoaDon] = hd;

        var useCase = new XuLyDonHangUseCase(hoaDonRepo, sanPhamRepo);

        // Thực thi
        var result = useCase.DuyetDonHang("HD100", "NV002", out string error);

        // Kiểm tra: Từ chối duyệt và trả về thông báo lỗi
        Assert.False(result);
        Assert.Contains("không ở trạng thái Chờ duyệt", error);
        Assert.Equal("DangGiao", hd.TrangThaiDonHang);
    }

    [Fact]
    public async Task CapNhatTrangThai_ThanhCong_ChuyenSangDangGiao()
    {
        // Sắp đặt
        var hoaDonRepo = new FakeHoaDonRepository();
        var sanPhamRepo = new FakeSanPhamRepository();

        var hd = new HoaDon("HD100", DateTime.UtcNow, "KH01", "123 Lê Lợi", "0909123456", "COD", "DangDongGoi", maNhanVien: "NV001");
        hoaDonRepo.Data[hd.MaHoaDon] = hd;

        var useCase = new XuLyDonHangUseCase(hoaDonRepo, sanPhamRepo);

        // Thực thi
        var result = await useCase.CapNhatTrangThaiAsync("HD100", "DangGiao", "NV001");

        // Kiểm tra
        Assert.True(result);
        Assert.Equal("DangGiao", hd.TrangThaiDonHang);
    }

    [Fact]
    public async Task HuyDonHang_ThanhCong_ChuyenTrangThaiVaHoanSanPham()
    {
        // Sắp đặt
        var hoaDonRepo = new FakeHoaDonRepository();
        var sanPhamRepo = new FakeSanPhamRepository();

        var sp = new SanPhamTrangSuc("SP01", "Nhẫn kim cương", "DM01", "Bạch kim", "12", 20000000m, 35000000m, "HetHang");
        sanPhamRepo.Data[sp.MaSanPham] = sp;

        var hd = new HoaDon("HD200", DateTime.UtcNow, "KH01", "123 Lê Lợi", "0909123456", "COD", "ChoDuyet");
        hd.ChiTietHoaDons.Add(new ChiTietHoaDon("HD200", "SP01", 35000000m, 1));
        hoaDonRepo.Data[hd.MaHoaDon] = hd;

        var useCase = new XuLyDonHangUseCase(hoaDonRepo, sanPhamRepo);

        // Thực thi
        var result = await useCase.HuyDonHangAsync("HD200");

        // Kiểm tra
        Assert.True(result);
        Assert.Equal("DaHuy", hd.TrangThaiDonHang);
        Assert.Equal("SanSang", sp.TrangThai);
    }

    [Fact]
    public async Task HuyDonHang_ThatBai_KhiDonDaGiao()
    {
        // Sắp đặt
        var hoaDonRepo = new FakeHoaDonRepository();
        var sanPhamRepo = new FakeSanPhamRepository();

        var hd = new HoaDon("HD300", DateTime.UtcNow, "KH01", "123 Lê Lợi", "0909123456", "COD", "DaGiao");
        hoaDonRepo.Data[hd.MaHoaDon] = hd;

        var useCase = new XuLyDonHangUseCase(hoaDonRepo, sanPhamRepo);

        // Thực thi
        var result = await useCase.HuyDonHangAsync("HD300");

        // Kiểm tra
        Assert.False(result);
        Assert.Equal("DaGiao", hd.TrangThaiDonHang);
    }

    [Fact]
    public async Task HuyDonHangChoKhach_ThanhCong_KhiChoDuyet()
    {
        var hoaDonRepo = new FakeHoaDonRepository();
        var sanPhamRepo = new FakeSanPhamRepository();

        var sp = new SanPhamTrangSuc("SP01", "Nhẫn kim cương", "DM01", "Bạch kim", "12", 20000000m, 35000000m, "HetHang");
        sanPhamRepo.Data[sp.MaSanPham] = sp;

        var hd = new HoaDon("HD400", DateTime.UtcNow, "KH01", "123 Lê Lợi", "0909123456", "COD", "ChoDuyet");
        hd.ChiTietHoaDons.Add(new ChiTietHoaDon("HD400", "SP01", 35000000m, 1));
        hoaDonRepo.Data[hd.MaHoaDon] = hd;

        var useCase = new XuLyDonHangUseCase(hoaDonRepo, sanPhamRepo);

        var (success, message) = await useCase.HuyDonHangChoKhachAsync("HD400", "KH01");

        Assert.True(success);
        Assert.Equal("Hủy đơn hàng thành công.", message);
        Assert.Equal("DaHuy", hd.TrangThaiDonHang);
        Assert.Equal("SanSang", sp.TrangThai);
    }

    [Fact]
    public async Task HuyDonHangChoKhach_ThatBai_KhiKhongOPhaiChoDuyet()
    {
        var hoaDonRepo = new FakeHoaDonRepository();
        var sanPhamRepo = new FakeSanPhamRepository();

        var hd = new HoaDon("HD401", DateTime.UtcNow, "KH01", "123 Lê Lợi", "0909123456", "COD", "DangDongGoi");
        hoaDonRepo.Data[hd.MaHoaDon] = hd;

        var useCase = new XuLyDonHangUseCase(hoaDonRepo, sanPhamRepo);

        var (success, message) = await useCase.HuyDonHangChoKhachAsync("HD401", "KH01");

        Assert.False(success);
        Assert.Contains("Chờ duyệt", message);
        Assert.Equal("DangDongGoi", hd.TrangThaiDonHang);
    }

    [Fact]
    public async Task HuyDonHangChoKhach_HoanTraSoLuongTonKho_KhiHuyThanhCong()
    {
        var hoaDonRepo = new FakeHoaDonRepository();
        var sanPhamRepo = new FakeSanPhamRepository();

        var sp = new SanPhamTrangSuc("SP001", "Nhẫn kim cương", "DM01", "Vàng 18K", "Size 10", 100m, 200m, "HetHang") { SoLuongTon = 0 };
        sanPhamRepo.Data[sp.MaSanPham] = sp;

        var hd = new HoaDon("HD402", DateTime.UtcNow, "KH01", "123 Lê Lợi", "0909123456", "COD", "ChoDuyet");
        hd.ChiTietHoaDons.Add(new ChiTietHoaDon("HD402", "SP001", 200m, 2, 0));
        hoaDonRepo.Data[hd.MaHoaDon] = hd;

        var useCase = new XuLyDonHangUseCase(hoaDonRepo, sanPhamRepo);

        var (success, _) = await useCase.HuyDonHangChoKhachAsync("HD402", "KH01");

        Assert.True(success);
        Assert.Equal(2, sp.SoLuongTon);
        Assert.Equal("SanSang", sp.TrangThai);
    }

    [Fact]
    public async Task HuyDonHangChoKhach_ThatBai_KhiCapNhatHoaDonTraVeFalse()
    {
        var hoaDonRepo = new FakeHoaDonRepository { ForceUpdateFail = true };
        var sanPhamRepo = new FakeSanPhamRepository();

        var hd = new HoaDon("HD403", DateTime.UtcNow, "KH01", "123 Lê Lợi", "0909123456", "COD", "ChoDuyet");
        hoaDonRepo.Data[hd.MaHoaDon] = hd;

        var useCase = new XuLyDonHangUseCase(hoaDonRepo, sanPhamRepo);

        var (success, message) = await useCase.HuyDonHangChoKhachAsync("HD403", "KH01");

        Assert.False(success);
        Assert.Equal("Không thể hủy đơn hàng.", message);
    }
}
