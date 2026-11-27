using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using BlinkBlink.Admin.Services;
using BlinkBlink.Admin.Views.Helpers;
using BlinkBlink.Application.Common.Logging;
using BlinkBlink.Domain.Entities.Catalog;
using BlinkBlink.Domain.Exceptions;

namespace BlinkBlink.Admin.Views.UserControls.Catalog;

/// <summary>
/// Màn hình Quản lý Sản phẩm & Tồn kho trang sức Blink Blink Jewelry.
/// Hỗ trợ tìm kiếm, lọc danh mục, xem chi tiết thuộc tính kim hoàn, thêm sản phẩm mới (có ảnh) và chỉnh sửa toàn diện thông tin sản phẩm.
/// </summary>
public class ProductsView : UserControl
{
    private readonly AdminServiceScope _services;
    private List<SanPhamTrangSuc> _allProducts = new();
    private List<DanhMuc> _allCategories = new();

    private TextBox _txtSearch = null!;
    private ComboBox _cboCategory = null!;
    private Button _btnAddProduct = null!;
    private Button _btnEditProduct = null!;
    private Button _btnToggleVisibility = null!;
    private Button _btnDeleteProduct = null!;
    private Button _btnRefresh = null!;

    private Label _lblKpiTotalSku = null!;
    private Label _lblKpiInStock = null!;
    private Label _lblKpiOutOfStock = null!;
    private Label _lblKpiTotalValue = null!;

    private DataGridView _dgvProducts = null!;

    public ProductsView()
    {
        _services = AdminServiceScope.Instance;
        InitializeComponents();
        LoadProductsData();
    }

    private void InitializeComponents()
    {
        this.Dock = DockStyle.Fill;
        this.BackColor = UITheme.CanvasBackground;
        this.Font = UITheme.RegularFont;

        // Top Header
        var topHeaderPanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 110,
            Padding = new Padding(20, 15, 20, 10),
            BackColor = UITheme.CanvasBackground
        };

        var pnlKpis = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            Width = 585,
            Height = 85,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false
        };

        pnlKpis.Controls.Add(CreateKpiCard("Tổng Mẫu (SKU)", out _lblKpiTotalSku, UITheme.TextPrimary));
        pnlKpis.Controls.Add(CreateKpiCard("Sẵn Sàng Bán", out _lblKpiInStock, UITheme.SuccessColor));
        pnlKpis.Controls.Add(CreateKpiCard("Chờ Nhập / Hết", out _lblKpiOutOfStock, UITheme.WarningColor));
        pnlKpis.Controls.Add(CreateKpiCard("Tổng Giá Trị (VND)", out _lblKpiTotalValue, UITheme.PrimaryGold));

        var pnlTitleContainer = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.Transparent,
            Padding = new Padding(0, 0, 15, 0)
        };

        var lblTitle = new Label
        {
            Text = "QUẢN LÝ SẢN PHẨM & TỒN KHO KIM HOÀN",
            Font = UITheme.HeaderFont,
            ForeColor = UITheme.TextPrimary,
            Dock = DockStyle.Top,
            Height = 32,
            AutoEllipsis = true,
            UseMnemonic = false
        };

        var lblSubTitle = new Label
        {
            Text = "Danh mục trang sức cao cấp, chất liệu, kích cỡ, kiểm soát tồn kho thực tế và cập nhật giá niêm yết",
            Font = UITheme.RegularFont,
            ForeColor = UITheme.TextSecondary,
            Dock = DockStyle.Top,
            Height = 40,
            AutoEllipsis = true,
            UseMnemonic = false
        };

        pnlTitleContainer.Controls.Add(lblSubTitle);
        pnlTitleContainer.Controls.Add(lblTitle);

        topHeaderPanel.Controls.Add(pnlTitleContainer);
        topHeaderPanel.Controls.Add(pnlKpis);
        pnlKpis.SendToBack();

        // Toolbar Panel Responsive chống tràn chữ
        var toolbarPanel = UITheme.CreateResponsiveToolbar();

        var lblSearch = new Label
        {
            Text = "Tìm kiếm:",
            AutoSize = true,
            ForeColor = UITheme.TextSecondary,
            Margin = new Padding(0, 8, 6, 0)
        };

        _txtSearch = new TextBox
        {
            Width = 190,
            Height = 28,
            Font = UITheme.RegularFont,
            PlaceholderText = "Tên, mã SP, chất liệu...",
            Margin = new Padding(0, 4, 15, 4)
        };
        _txtSearch.TextChanged += (s, e) => FilterProducts();

        var lblCat = new Label
        {
            Text = "Danh mục:",
            AutoSize = true,
            ForeColor = UITheme.TextSecondary,
            Margin = new Padding(0, 8, 6, 0)
        };

        _cboCategory = new ComboBox
        {
            Width = 170,
            DropDownStyle = ComboBoxStyle.DropDownList,
            Font = UITheme.RegularFont,
            Margin = new Padding(0, 4, 15, 4)
        };
        _cboCategory.SelectedIndexChanged += (s, e) => FilterProducts();

        _btnAddProduct = UITheme.CreateFlatButton("+ Thêm Sản Phẩm Mới", UITheme.DarkHeader, Color.White);
        _btnAddProduct.Margin = new Padding(0, 2, 8, 2);
        _btnAddProduct.Click += (s, e) => OpenProductEditDialog(isEdit: false);

        _btnEditProduct = UITheme.CreateFlatButton("✏ Chỉnh Sửa Chi Tiết", UITheme.PrimaryGold, Color.Black);
        _btnEditProduct.Margin = new Padding(0, 2, 8, 2);
        _btnEditProduct.Click += (s, e) => EditSelectedProduct();

        _btnToggleVisibility = UITheme.CreateFlatButton("👁 Ẩn / Hiện SP", Color.FromArgb(71, 85, 105), Color.White);
        _btnToggleVisibility.Margin = new Padding(0, 2, 8, 2);
        _btnToggleVisibility.Click += (s, e) => ToggleSelectedProductVisibility();

        _btnDeleteProduct = UITheme.CreateFlatButton("🗑 Xóa Sản Phẩm", UITheme.DangerColor, Color.White);
        _btnDeleteProduct.Margin = new Padding(0, 2, 8, 2);
        _btnDeleteProduct.Click += (s, e) => DeleteSelectedProduct();

        _btnRefresh = UITheme.CreateFlatButton("⟳ Nạp Lại", Color.FromArgb(241, 245, 249), UITheme.TextPrimary);
        _btnRefresh.Margin = new Padding(0, 2, 0, 2);
        _btnRefresh.Click += (s, e) => LoadProductsData();

        toolbarPanel.Controls.Add(lblSearch);
        toolbarPanel.Controls.Add(_txtSearch);
        toolbarPanel.Controls.Add(lblCat);
        toolbarPanel.Controls.Add(_cboCategory);
        toolbarPanel.Controls.Add(_btnAddProduct);
        toolbarPanel.Controls.Add(_btnEditProduct);
        toolbarPanel.Controls.Add(_btnToggleVisibility);
        toolbarPanel.Controls.Add(_btnDeleteProduct);
        toolbarPanel.Controls.Add(_btnRefresh);

        // Grid Container
        var pnlGridContainer = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(20, 10, 20, 20),
            BackColor = UITheme.CanvasBackground
        };

        var pnlWhiteCard = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            Padding = new Padding(1)
        };

        _dgvProducts = new DataGridView();
        UITheme.ApplyGridViewStyle(_dgvProducts);
        ConfigureGridColumns();
        _dgvProducts.CellDoubleClick += (s, e) => EditSelectedProduct();

        pnlWhiteCard.Controls.Add(_dgvProducts);
        pnlGridContainer.Controls.Add(pnlWhiteCard);

        this.Controls.Add(pnlGridContainer);
        this.Controls.Add(toolbarPanel);
        this.Controls.Add(topHeaderPanel);
    }

    private Panel CreateKpiCard(string title, out Label lblValue, Color valueColor)
    {
        var card = new Panel
        {
            Width = 140,
            Height = 75,
            BackColor = Color.White,
            Margin = new Padding(3),
            Padding = new Padding(8, 8, 8, 8)
        };

        var lblT = new Label
        {
            Text = title,
            ForeColor = UITheme.TextSecondary,
            Font = new Font(FontFamily.GenericSansSerif, 8.5F, FontStyle.Regular),
            Dock = DockStyle.Top,
            Height = 20
        };

        lblValue = new Label
        {
            Text = "0",
            ForeColor = valueColor,
            Font = UITheme.KpiNumberFont,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };

        card.Controls.Add(lblValue);
        card.Controls.Add(lblT);
        return card;
    }

    private void ConfigureGridColumns()
    {
        _dgvProducts.Columns.Clear();
        // Cấu hình không tự động co ép cột (None) để khi nội dung dài hoặc màn hình hẹp sẽ tự kích hoạt thanh cuộn ngang mượt mà
        _dgvProducts.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
        _dgvProducts.ScrollBars = ScrollBars.Both;

        var colMa = new DataGridViewTextBoxColumn 
        { 
            Name = "MaSanPham", 
            HeaderText = "MÃ SP", 
            Width = 95 
        };
        colMa.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleLeft;
        colMa.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;

        var colTen = new DataGridViewTextBoxColumn 
        { 
            Name = "TenSanPham", 
            HeaderText = "TÊN TRANG SỨC", 
            Width = 240 
        };
        colTen.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleLeft;
        colTen.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;

        var colMaNhom = new DataGridViewTextBoxColumn 
        { 
            Name = "MaNhom", 
            HeaderText = "MÃ NHÓM", 
            Width = 120,
            DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter }
        };
        colMaNhom.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;

        var colDm = new DataGridViewTextBoxColumn 
        { 
            Name = "MaDanhMuc", 
            HeaderText = "DANH MỤC", 
            Width = 110,
            DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter }
        };
        colDm.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;

        var colChatLieu = new DataGridViewTextBoxColumn 
        { 
            Name = "ChatLieu", 
            HeaderText = "CHẤT LIỆU", 
            Width = 160 
        };
        colChatLieu.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleLeft;
        colChatLieu.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;

        var colSize = new DataGridViewTextBoxColumn 
        { 
            Name = "Size", 
            HeaderText = "KÍCH CỠ", 
            Width = 95,
            DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter }
        };
        colSize.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;

        var colGiaNhap = new DataGridViewTextBoxColumn 
        { 
            Name = "GiaNhap", 
            HeaderText = "GIÁ NHẬP BÌNH QUÂN\n(VND)", 
            Width = 175, 
            DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight, Font = UITheme.TabularNumericFont } 
        };
        colGiaNhap.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight;

        var colTyLeLoiNhuan = new DataGridViewTextBoxColumn 
        { 
            Name = "TyLeLoiNhuan", 
            HeaderText = "% LỢI NHUẬN", 
            Width = 115, 
            DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter, Font = UITheme.TabularNumericFont } 
        };
        colTyLeLoiNhuan.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;

        var colGiaBan = new DataGridViewTextBoxColumn 
        { 
            Name = "GiaBan", 
            HeaderText = "ĐƠN GIÁ BÁN\n(VND)", 
            Width = 160, 
            DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight, Font = UITheme.TabularNumericFont, ForeColor = UITheme.PrimaryGold } 
        };
        colGiaBan.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight;

        var colGiamGia = new DataGridViewTextBoxColumn 
        { 
            Name = "PhanTramGiamGia", 
            HeaderText = "% GIẢM GIÁ", 
            Width = 115, 
            DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter, Font = UITheme.TabularNumericFont } 
        };
        colGiamGia.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;

        var colTrangThai = new DataGridViewTextBoxColumn 
        { 
            Name = "TrangThai", 
            HeaderText = "TRẠNG THÁI KHO", 
            Width = 140 
        };
        colTrangThai.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleLeft;
        colTrangThai.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;

        var colAnHien = new DataGridViewTextBoxColumn
        {
            Name = "IsHidden",
            HeaderText = "HIỂN THỊ",
            Width = 110,
            DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter }
        };
        colAnHien.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;

        var colTonKho = new DataGridViewTextBoxColumn 
        { 
            Name = "SoLuongTon", 
            HeaderText = "TỒN KHO", 
            Width = 95, 
            DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter, Font = UITheme.TabularNumericFont } 
        };
        colTonKho.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;

        var colHinhAnh = new DataGridViewTextBoxColumn 
        { 
            Name = "HinhAnh", 
            HeaderText = "HÌNH ẢNH", 
            Width = 95, 
            DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter } 
        };
        colHinhAnh.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;

        _dgvProducts.Columns.AddRange(colMa, colTen, colMaNhom, colDm, colChatLieu, colSize, colGiaNhap, colTyLeLoiNhuan, colGiaBan, colGiamGia, colTonKho, colTrangThai, colAnHien, colHinhAnh);
    }

    public void LoadProductsData()
    {
        if (!_services.IsDatabaseConnected)
        {
            _allProducts = new List<SanPhamTrangSuc>();
            _allCategories = new List<DanhMuc>();
            PopulateCategoryDropdown();
            UpdateKpis();
            FilterProducts();
            return;
        }

        try
        {
            _allProducts = _services.SanPhamRepo.LayTatCa();
            _allCategories = _services.DanhMucRepo.LayTatCa();

            PopulateCategoryDropdown();
            UpdateKpis();
            FilterProducts();
        }
        catch (Exception ex)
        {
            _services.Logger.LogWarning(nameof(ProductsView), "Không thể tải sản phẩm từ CSDL.", ErrorCodes.DatabaseUnavailable, ex);
            _allProducts = new List<SanPhamTrangSuc>();
            _allCategories = new List<DanhMuc>();
            PopulateCategoryDropdown();
            UpdateKpis();
            FilterProducts();
        }
    }

    private void PopulateCategoryDropdown()
    {
        var previousSelected = _cboCategory.SelectedItem?.ToString();
        _cboCategory.Items.Clear();
        _cboCategory.Items.Add("Tất Cả Danh Mục");

        foreach (var c in _allCategories)
        {
            _cboCategory.Items.Add(c.MaDanhMuc);
        }

        if (!string.IsNullOrEmpty(previousSelected) && _cboCategory.Items.Contains(previousSelected))
        {
            _cboCategory.SelectedItem = previousSelected;
        }
        else
        {
            _cboCategory.SelectedIndex = 0;
        }
    }

    private void UpdateKpis()
    {
        var viVn = new CultureInfo("vi-VN");
        // Sẵn sàng bán: Các sản phẩm có tồn kho thực tế > 0 và trạng thái là SanSang
        var inStock = _allProducts.Count(p => p.SoLuongTon > 0 && string.Equals(p.TrangThai, "SanSang", StringComparison.OrdinalIgnoreCase));
        // Chờ nhập / Hết hàng: Các sản phẩm chưa nhập hàng (ChuaNhap) hoặc đã hết hàng (HetHang / tồn <= 0)
        var outOfStock = _allProducts.Count(p => p.SoLuongTon <= 0 || string.Equals(p.TrangThai, "HetHang", StringComparison.OrdinalIgnoreCase) || string.Equals(p.TrangThai, "ChuaNhap", StringComparison.OrdinalIgnoreCase));

        _lblKpiTotalSku.Text = _allProducts.Count.ToString("N0", viVn);
        _lblKpiInStock.Text = inStock.ToString("N0", viVn);
        _lblKpiOutOfStock.Text = outOfStock.ToString("N0", viVn);
        _lblKpiTotalValue.Text = _allProducts.Sum(p => p.GiaBan).ToString("N0", viVn);
    }

    private void FilterProducts()
    {
        var query = _txtSearch.Text.Trim().ToLowerInvariant();
        var selectedCat = _cboCategory.SelectedItem?.ToString() ?? "Tất Cả Danh Mục";

        var filtered = _allProducts.Where(p =>
        {
            var matchSearch = string.IsNullOrEmpty(query) ||
                              p.MaSanPham.ToLowerInvariant().Contains(query) ||
                              p.TenSanPham.ToLowerInvariant().Contains(query) ||
                              p.ChatLieu.ToLowerInvariant().Contains(query);

            var matchCat = selectedCat == "Tất Cả Danh Mục" ||
                           string.Equals(p.MaDanhMuc, selectedCat, StringComparison.OrdinalIgnoreCase) ||
                           (string.Equals(selectedCat, "DM00", StringComparison.OrdinalIgnoreCase) && (string.IsNullOrWhiteSpace(p.MaDanhMuc) || p.MaDanhMuc == "0"));

            return matchSearch && matchCat;
        }).ToList();

        _dgvProducts.Rows.Clear();
        var viVn = new CultureInfo("vi-VN");

        foreach (var p in filtered)
        {
            var hasImage = "-";
            if (!string.IsNullOrWhiteSpace(p.HinhAnh))
            {
                if (p.HinhAnh.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                    p.HinhAnh.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                {
                    hasImage = "🌐 Link web";
                }
                else if (p.HinhAnh.StartsWith("/images/", StringComparison.OrdinalIgnoreCase))
                {
                    hasImage = "📁 Ảnh kho";
                }
                else
                {
                    hasImage = "🖼 File máy";
                }
            }
            var discountText = p.PhanTramGiamGia > 0 ? $"{p.PhanTramGiamGia}%" : "0%";
            var loiNhuanText = $"{p.TyLeLoiNhuan:0.##}%";
            var maNhomText = string.IsNullOrWhiteSpace(p.MaNhom) || p.MaNhom == "0" ? "0" : p.MaNhom;
            var anHienText = p.IsHidden ? "👁️ Đang ẩn" : "🟢 Đang hiện";
            var rowIdx = _dgvProducts.Rows.Add(
                p.MaSanPham,
                p.TenSanPham,
                maNhomText,
                p.MaDanhMuc,
                p.ChatLieu,
                p.Size,
                p.GiaNhap.ToString("N0", viVn),
                loiNhuanText,
                p.GiaBan.ToString("N0", viVn),
                discountText,
                p.SoLuongTon.ToString("N0", viVn),
                FormatStatusText(p.TrangThai),
                anHienText,
                hasImage
            );

            var cellAnHien = _dgvProducts.Rows[rowIdx].Cells["IsHidden"];
            if (p.IsHidden)
            {
                cellAnHien.Style.ForeColor = UITheme.TextSecondary;
                cellAnHien.Style.Font = new Font("Segoe UI", 9F, FontStyle.Italic);
            }
            else
            {
                cellAnHien.Style.ForeColor = Color.FromArgb(16, 185, 129);
                cellAnHien.Style.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            }

            var cellDiscount = _dgvProducts.Rows[rowIdx].Cells["PhanTramGiamGia"];
            if (p.PhanTramGiamGia > 0)
            {
                cellDiscount.Style.ForeColor = UITheme.DangerColor;
                cellDiscount.Style.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
            }

            var cellTonKho = _dgvProducts.Rows[rowIdx].Cells["SoLuongTon"];
            if (p.SoLuongTon > 0)
            {
                cellTonKho.Style.ForeColor = Color.FromArgb(16, 185, 129); // Xanh lục ngọc
                cellTonKho.Style.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
            }
            else
            {
                cellTonKho.Style.ForeColor = UITheme.DangerColor;
                cellTonKho.Style.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
            }

            var cellStatus = _dgvProducts.Rows[rowIdx].Cells["TrangThai"];
            if (string.Equals(p.TrangThai, "SanSang", StringComparison.OrdinalIgnoreCase))
                cellStatus.Style.ForeColor = UITheme.SuccessColor;
            else if (string.Equals(p.TrangThai, "HetHang", StringComparison.OrdinalIgnoreCase))
                cellStatus.Style.ForeColor = UITheme.DangerColor;
            else if (string.Equals(p.TrangThai, "ChuaNhap", StringComparison.OrdinalIgnoreCase))
                cellStatus.Style.ForeColor = UITheme.WarningColor;
            else
                cellStatus.Style.ForeColor = UITheme.TextSecondary;
        }

        if (_dgvProducts.Rows.Count > 0)
        {
            _dgvProducts.Rows[0].Selected = true;
        }
    }

    private static string FormatStatusText(string status)
    {
        return status switch
        {
            "SanSang" => "Sẵn Sàng Bán",
            "HetHang" => "Hết Hàng",
            "ChuaNhap" => "Chưa Nhập Hàng",
            "DangBaoHanh" => "Đang Bảo Hành",
            _ => status
        };
    }

    private void EditSelectedProduct()
    {
        if (_dgvProducts.SelectedRows.Count == 0)
        {
            MessageBox.Show("Vui lòng chọn sản phẩm cần chỉnh sửa.", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var maSP = _dgvProducts.SelectedRows[0].Cells["MaSanPham"].Value?.ToString();
        var targetProduct = _allProducts.FirstOrDefault(p => p.MaSanPham == maSP);
        if (targetProduct == null) return;

        OpenProductEditDialog(isEdit: true, targetProduct);
    }

    private void OpenProductEditDialog(bool isEdit, SanPhamTrangSuc? target = null)
    {
        using var dialog = new ProductEditDialog(isEdit, target);
        if (dialog.ShowDialog() == DialogResult.OK)
        {
            LoadProductsData();
        }
    }

    /// <summary>
    /// Chuyển đổi trạng thái Ẩn/Hiện của sản phẩm đang được chọn trong danh sách.
    /// Sản phẩm bị ẩn sẽ không hiển thị trên Web mua hàng và giao diện bán hàng offline.
    /// </summary>
    private void ToggleSelectedProductVisibility()
    {
        if (_dgvProducts.SelectedRows.Count == 0)
        {
            MessageBox.Show("Vui lòng chọn một sản phẩm trong danh sách để thay đổi trạng thái ẩn/hiện.", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var maSP = _dgvProducts.SelectedRows[0].Cells["MaSanPham"].Value?.ToString();
        var targetProduct = _allProducts.FirstOrDefault(p => p.MaSanPham == maSP);
        if (targetProduct == null) return;

        var newState = !targetProduct.IsHidden;
        var actionText = newState ? "ẨN sản phẩm này (không hiển thị trên Web và POS)" : "HIỂN THỊ lại sản phẩm này (cho phép bán trên Web và POS)";

        var confirm = MessageBox.Show(
            $"Bạn có chắc chắn muốn {actionText} đối với sản phẩm:\n[{targetProduct.MaSanPham}] {targetProduct.TenSanPham}?",
            "Xác nhận thay đổi trạng thái hiển thị",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question);

        if (confirm == DialogResult.Yes)
        {
            targetProduct.IsHidden = newState;
            if (_services.SanPhamRepo.LuuSanPham(targetProduct))
            {
                LoadProductsData();
                MessageBox.Show(
                    $"Đã cập nhật: Sản phẩm [{targetProduct.MaSanPham}] hiện đã {(newState ? "ĐƯỢC ẨN" : "HIỂN THỊ TRỞ LẠI")}.",
                    "Thành công",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }
            else
            {
                targetProduct.IsHidden = !newState;
                MessageBox.Show(
                    "Không thể cập nhật trạng thái hiển thị sản phẩm.",
                    "Lỗi",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }
    }

    /// <summary>
    /// Xóa vĩnh viễn sản phẩm được chọn nếu chưa từng phát sinh chứng từ/giao dịch (nhập kho, bán hàng, kiểm kê, bảo hành).
    /// Nếu đã từng có giao dịch, hiển thị hộp thoại cảnh báo từ chối và hướng dẫn/gợi ý chuyển sang trạng thái Ẩn.
    /// </summary>
    private void DeleteSelectedProduct()
    {
        if (_dgvProducts.SelectedRows.Count == 0)
        {
            MessageBox.Show("Vui lòng chọn một sản phẩm trong danh sách cần xóa.", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var maSP = _dgvProducts.SelectedRows[0].Cells["MaSanPham"].Value?.ToString();
        var targetProduct = _allProducts.FirstOrDefault(p => p.MaSanPham == maSP);
        if (targetProduct == null) return;

        // Kiểm tra xem sản phẩm đã từng phát sinh chứng từ/giao dịch hay chưa
        if (_services.SanPhamRepo.KiemTraPhatSinhGiaoDich(targetProduct.MaSanPham, out var lyDo))
        {
            var msg = $"KHÔNG THỂ XÓA sản phẩm [{targetProduct.MaSanPham}] {targetProduct.TenSanPham}.\n" +
                      $"Lý do: {lyDo}\n\n" +
                      "Theo quy chuẩn kế toán và toàn vẹn dữ liệu kho, sản phẩm đã có chứng từ/giao dịch chỉ có thể chuyển sang trạng thái ẨN để ngừng kinh doanh.\n\n" +
                      "Bạn có muốn chuyển sản phẩm này sang trạng thái ẨN ngay bây giờ không?";

            var result = MessageBox.Show(msg, "Từ chối xóa - Ràng buộc giao dịch", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (result == DialogResult.Yes)
            {
                targetProduct.IsHidden = true;
                _services.SanPhamRepo.LuuSanPham(targetProduct);
                LoadProductsData();
                MessageBox.Show($"Đã chuyển sản phẩm [{targetProduct.MaSanPham}] sang trạng thái ẨN.", "Thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            return;
        }

        // Nếu chưa từng phát sinh giao dịch, cảnh báo và xác nhận xóa
        var confirm = MessageBox.Show(
            $"CẢNH BÁO: Bạn có chắc chắn muốn xóa VĨNH VIỄN sản phẩm:\n[{targetProduct.MaSanPham}] {targetProduct.TenSanPham}?\n\nThao tác này sẽ xóa toàn bộ thông tin sản phẩm và không thể hoàn tác!",
            "Xác nhận xóa vĩnh viễn sản phẩm",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning);

        if (confirm == DialogResult.Yes)
        {
            var success = _services.QuanLySanPham.XoaSanPham(targetProduct.MaSanPham, out var thongBao);
            if (success)
            {
                LoadProductsData();
                MessageBox.Show(thongBao, "Xóa sản phẩm thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else
            {
                MessageBox.Show(thongBao, "Lỗi xóa sản phẩm", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
