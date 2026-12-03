using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Web;
using System.Web.Mvc;
using QL_WebBanTraSua.Filters;
using QL_WebBanTraSua.Models;

namespace QL_WebBanTraSua.Controllers
{
    [RoleAuthorize("admin")]
    public class AdminController : Controller
    {
        db_trasuaEntities data = new db_trasuaEntities();

        // Giải phóng kết nối cơ sở dữ liệu khi controller kết thúc
        protected override void Dispose(bool dangGiaiPhong)
        {
            if (dangGiaiPhong)
            {
                data.Dispose();
            }
            base.Dispose(dangGiaiPhong);
        }

        // Đọc giá trị số nguyên dài (ID) từ FormCollection, trả về 0 nếu không hợp lệ
        private long LayMaTuForm(FormCollection fc, string tenTruong)
        {
            long ketQua;
            if (fc != null && long.TryParse(fc[tenTruong], out ketQua))
            {
                return ketQua;
            }
            return 0;
        }

        // Đọc chuỗi văn bản từ FormCollection và cắt khoảng trắng hai đầu
        private string LayChuoiTuForm(FormCollection fc, string tenTruong)
        {
            if (fc == null || string.IsNullOrEmpty(fc[tenTruong]))
            {
                return "";
            }
            return fc[tenTruong].Trim();
        }

        // Đọc giá trị đúng/sai từ ô checkbox hoặc radio trong FormCollection
        private bool LayTrangThaiTuForm(FormCollection fc, string tenTruong)
        {
            string giaTri = LayChuoiTuForm(fc, tenTruong).ToLower();
            return giaTri.Contains("true");
        }

        // Đọc giá trị tiền tệ kiểu decimal từ FormCollection
        private decimal? LaySoTienTuForm(FormCollection fc, string tenTruong)
        {
            string giaTri = LayChuoiTuForm(fc, tenTruong);
            if (string.IsNullOrEmpty(giaTri)) return null;

            decimal ketQua;
            if (decimal.TryParse(giaTri, NumberStyles.Any, CultureInfo.InvariantCulture, out ketQua))
            {
                return ketQua;
            }
            if (decimal.TryParse(giaTri, NumberStyles.Any, CultureInfo.CurrentCulture, out ketQua))
            {
                return ketQua;
            }
            return null;
        }

        // Đọc giá trị số thực kiểu double từ FormCollection
        private double? LaySoThucTuForm(FormCollection fc, string tenTruong)
        {
            string giaTri = LayChuoiTuForm(fc, tenTruong);
            if (string.IsNullOrEmpty(giaTri)) return null;

            double ketQua;
            if (double.TryParse(giaTri, NumberStyles.Any, CultureInfo.InvariantCulture, out ketQua))
            {
                return ketQua;
            }
            if (double.TryParse(giaTri, NumberStyles.Any, CultureInfo.CurrentCulture, out ketQua))
            {
                return ketQua;
            }
            return null;
        }

        // Đọc giá trị số nguyên int từ FormCollection
        private int? LaySoNguyenTuForm(FormCollection fc, string tenTruong)
        {
            string giaTri = LayChuoiTuForm(fc, tenTruong);
            if (string.IsNullOrEmpty(giaTri)) return null;

            int ketQua;
            if (int.TryParse(giaTri, out ketQua))
            {
                return ketQua;
            }
            return null;
        }

        // Lưu tệp ảnh tải lên vào thư mục Content/images/products và trả về đường dẫn tương đối
        private string LuuAnhSanPham(HttpPostedFileBase tepAnh)
        {
            if (tepAnh == null || tepAnh.ContentLength <= 0) return null;

            string duoiTep = Path.GetExtension(tepAnh.FileName).ToLower();
            string tenTepMoi = Guid.NewGuid().ToString("N") + duoiTep;
            string thuMucLuu = Server.MapPath("~/Content/images/products/");
            if (!Directory.Exists(thuMucLuu))
            {
                Directory.CreateDirectory(thuMucLuu);
            }
            tepAnh.SaveAs(Path.Combine(thuMucLuu, tenTepMoi));
            return "products/" + tenTepMoi;
        }

        // Thêm, cập nhật hoặc xóa biến thể size (S, M, L) theo lựa chọn trên form
        private void CapNhatBienTheSize(product sp, string tenSize, bool duocChon, decimal? giaSize)
        {
            var bienTheCu = sp.product_variants != null
                ? sp.product_variants.FirstOrDefault(v => v.size == tenSize)
                : null;

            if (duocChon && giaSize.HasValue && giaSize.Value > 0)
            {
                if (bienTheCu != null)
                {
                    bienTheCu.price = giaSize.Value;
                    bienTheCu.updated_at = DateTime.Now;
                }
                else
                {
                    data.product_variants.Add(new product_variants
                    {
                        product_id = sp.id,
                        size = tenSize,
                        price = giaSize.Value,
                        created_at = DateTime.Now,
                        updated_at = DateTime.Now
                    });
                }
            }
            else if (!duocChon && bienTheCu != null)
            {
                bool daCoTrongDon = data.order_items.Any(ct => ct.variant_id == bienTheCu.id);
                if (!daCoTrongDon)
                {
                    data.product_variants.Remove(bienTheCu);
                }
            }
        }

        // Xác định hạng thành viên (Đồng, Bạc, Vàng, Kim Cương) dựa trên tổng điểm
        private string XacDinhHangThanhVien(int soDiem)
        {
            if (soDiem >= 1000) return "Kim Cương";
            if (soDiem >= 500) return "Vàng";
            if (soDiem >= 100) return "Bạc";
            return "Đồng";
        }

        // Cộng điểm tích lũy cho khách hàng khi đơn hàng hoàn thành (1 điểm / 10.000đ)
        private void CongDiemThanhVien(user khachHang, decimal tongThanhToan)
        {
            if (khachHang == null) return;
            int diemCong = (int)Math.Floor(tongThanhToan / 10000m);
            if (diemCong <= 0) return;

            khachHang.points += diemCong;
            khachHang.tier = XacDinhHangThanhVien(khachHang.points);
            khachHang.updated_at = DateTime.Now;
        }

        // Trừ lại điểm tích lũy nếu đơn đã hoàn thành bị chuyển sang hủy
        private void TruDiemThanhVien(user khachHang, decimal tongThanhToan)
        {
            if (khachHang == null) return;
            int diemTru = (int)Math.Floor(tongThanhToan / 10000m);
            if (diemTru <= 0) return;

            khachHang.points = Math.Max(0, khachHang.points - diemTru);
            khachHang.tier = XacDinhHangThanhVien(khachHang.points);
            khachHang.updated_at = DateTime.Now;
        }

        // Hoàn lại số lượng nguyên liệu đã trừ về kho khi hủy đơn hàng (tránh hoàn trùng)
        private void HoanKhoKhiHuyDon(order donHang)
        {
            if (donHang == null) return;

            bool daHoanKho = data.inventory_transactions
                .Any(gd => gd.order_id == donHang.id && gd.transaction_type == "import_cancel" && gd.quantity_changed > 0);
            if (daHoanKho) return;

            var dsDaTru = data.inventory_transactions
                .Include(gd => gd.ingredient)
                .Where(gd => gd.order_id == donHang.id && gd.quantity_changed < 0)
                .ToList();

            string ghiChuHoan = "Hoàn kho tự động từ hủy đơn hàng #" + donHang.id;

            foreach (var gd in dsDaTru)
            {
                double luongHoan = Math.Abs(gd.quantity_changed);
                if (luongHoan <= 0) continue;

                var nguyenLieu = gd.ingredient ?? data.ingredients.Find(gd.ingredient_id);
                if (nguyenLieu != null)
                {
                    nguyenLieu.stock_quantity += luongHoan;
                    nguyenLieu.updated_at = DateTime.Now;

                    data.inventory_transactions.Add(new inventory_transactions
                    {
                        ingredient_id = nguyenLieu.id,
                        order_id = donHang.id,
                        quantity_changed = luongHoan,
                        transaction_type = "import_cancel",
                        note = ghiChuHoan,
                        created_at = DateTime.Now
                    });
                }
            }
        }

        // Ghi nhận thao tác quản trị vào bảng nhật ký hệ thống (audit_logs)
        private void GhiNhatKy(string hanhDong, string moTa, string loaiDoiTuong, string maDoiTuong)
        {
            long? maNguoiDung = Session["UserId"] != null ? (long?)Convert.ToInt64(Session["UserId"]) : null;
            string diaChiIp = Request != null ? Request.UserHostAddress : null;
            string trinhDuyet = Request != null ? Request.UserAgent : null;

            data.audit_logs.Add(new audit_logs
            {
                user_id = maNguoiDung,
                user_email = Session["UserEmail"] as string,
                user_role = Session["UserRole"] as string,
                action = hanhDong,
                description = moTa,
                target_type = loaiDoiTuong,
                target_id = maDoiTuong,
                ip_address = diaChiIp != null && diaChiIp.Length > 45 ? diaChiIp.Substring(0, 45) : diaChiIp,
                user_agent = trinhDuyet,
                created_at = DateTime.Now,
                updated_at = DateTime.Now
            });
        }

        // Hiển thị trang tổng quan với doanh thu, số lượng đơn, cảnh báo tồn kho và đơn gần đây
        public ActionResult Index()
        {
            ViewBag.ActiveMenu = "Dashboard";

            DateTime homNay = DateTime.Today;

            decimal tongDoanhThu = data.orders
                .Where(d => d.order_status == "completed")
                .Select(d => (decimal?)d.final_total)
                .DefaultIfEmpty(0)
                .Sum() ?? 0;

            decimal doanhThuHomNay = data.orders
                .Where(d => d.order_status == "completed" && d.created_at >= homNay)
                .Select(d => (decimal?)d.final_total)
                .DefaultIfEmpty(0)
                .Sum() ?? 0;

            int tongDonHang = data.orders.Count();
            int donChoDuyet = data.orders.Count(d => d.order_status == "pending");
            int donDangPha = data.orders.Count(d => d.order_status == "preparing");
            int donDangGiao = data.orders.Count(d => d.order_status == "shipping");
            int donHoanThanh = data.orders.Count(d => d.order_status == "completed");
            int donDaHuy = data.orders.Count(d => d.order_status == "cancelled");

            int tongSanPham = data.products.Count();
            int tongKhachHang = data.users.Count(nd => nd.role == "customer");
            int tongNhanVien = data.users.Count(nd => nd.role != "customer");

            var dsCanhBaoKho = data.ingredients
                .Where(nl => nl.stock_quantity <= nl.min_stock)
                .OrderBy(nl => nl.stock_quantity)
                .Take(8)
                .ToList();

            var dsDonGanDay = data.orders
                .Include(d => d.user)
                .OrderByDescending(d => d.created_at)
                .Take(6)
                .ToList();

            ViewBag.TongDoanhThu = tongDoanhThu;
            ViewBag.DoanhThuHomNay = doanhThuHomNay;
            ViewBag.TongDonHang = tongDonHang;
            ViewBag.DonChoDuyet = donChoDuyet;
            ViewBag.DonDangPha = donDangPha;
            ViewBag.DonDangGiao = donDangGiao;
            ViewBag.DonHoanThanh = donHoanThanh;
            ViewBag.DonDaHuy = donDaHuy;
            ViewBag.TongSanPham = tongSanPham;
            ViewBag.TongKhachHang = tongKhachHang;
            ViewBag.TongNhanVien = tongNhanVien;
            ViewBag.DsCanhBaoKho = dsCanhBaoKho;

            return View(dsDonGanDay);
        }

        // Hiển thị danh sách món nước và lọc theo từ khóa, danh mục, trạng thái bán
        public ActionResult QuanLySanPham(string tuKhoa, long? maDanhMuc, string trangThai)
        {
            ViewBag.ActiveMenu = "SanPham";

            var truyVan = data.products
                .Include(sp => sp.category)
                .Include(sp => sp.product_variants)
                .AsQueryable();

            if (!string.IsNullOrEmpty(tuKhoa))
            {
                string tim = tuKhoa.Trim().ToLower();
                truyVan = truyVan.Where(sp => sp.name.ToLower().Contains(tim));
            }

            if (maDanhMuc.HasValue && maDanhMuc.Value > 0)
            {
                truyVan = truyVan.Where(sp => sp.category_id == maDanhMuc.Value);
            }

            if (!string.IsNullOrEmpty(trangThai))
            {
                if (trangThai == "active")
                    truyVan = truyVan.Where(sp => sp.is_active == true);
                else if (trangThai == "inactive")
                    truyVan = truyVan.Where(sp => sp.is_active == false);
            }

            var dsSanPham = truyVan.OrderByDescending(sp => sp.id).ToList();

            ViewBag.DsDanhMuc = data.categories.OrderBy(dm => dm.name).ToList();
            ViewBag.TuKhoa = tuKhoa;
            ViewBag.MaDanhMuc = maDanhMuc;
            ViewBag.TrangThai = trangThai;

            return View(dsSanPham);
        }

        // Hiển thị form thêm mới món nước cùng danh sách danh mục
        public ActionResult ThemSanPham()
        {
            ViewBag.ActiveMenu = "SanPham";
            ViewBag.DsDanhMuc = new SelectList(
                data.categories.Where(dm => dm.is_active).OrderBy(dm => dm.name).ToList(),
                "id", "name"
            );
            return View();
        }

        // Nhận dữ liệu form, lưu món nước mới, ảnh đại diện và các size áp dụng
        [HttpPost]
        [ValidateAntiForgeryToken]
        // Nhận dữ liệu form, lưu món nước mới, ảnh đại diện và các size áp dụng
        public ActionResult ThemSanPham(FormCollection fc, HttpPostedFileBase tepAnh)
        {
            ViewBag.ActiveMenu = "SanPham";

            string tenSP = LayChuoiTuForm(fc, "tenSP");
            long maDanhMuc = LayMaTuForm(fc, "maDanhMuc");
            string moTa = LayChuoiTuForm(fc, "moTa");
            string duongDanAnh = LayChuoiTuForm(fc, "duongDanAnh");
            bool dangMoBan = LayTrangThaiTuForm(fc, "trangThaiBan");

            string[] dsSizeChon = fc.GetValues("sizeApDung") ?? new string[0];
            bool chonS = dsSizeChon.Contains("S");
            bool chonM = dsSizeChon.Contains("M");
            bool chonL = dsSizeChon.Contains("L");

            decimal? giaS = LaySoTienTuForm(fc, "giaSizeS");
            decimal? giaM = LaySoTienTuForm(fc, "giaSizeM");
            decimal? giaL = LaySoTienTuForm(fc, "giaSizeL");

            var spMoi = new product
            {
                name = tenSP,
                category_id = maDanhMuc,
                description = moTa,
                image = duongDanAnh,
                is_active = dangMoBan
            };

            if (string.IsNullOrWhiteSpace(tenSP))
            {
                ModelState.AddModelError("name", "Tên món nước không được để trống.");
            }
            if (maDanhMuc <= 0)
            {
                ModelState.AddModelError("category_id", "Vui lòng chọn danh mục hợp lệ.");
            }

            if (ModelState.IsValid)
            {
                string anhUpload = LuuAnhSanPham(tepAnh);
                if (!string.IsNullOrEmpty(anhUpload))
                {
                    spMoi.image = anhUpload;
                }

                spMoi.created_at = DateTime.Now;
                spMoi.updated_at = DateTime.Now;
                data.products.Add(spMoi);
                data.SaveChanges();

                CapNhatBienTheSize(spMoi, "S", chonS, giaS);
                CapNhatBienTheSize(spMoi, "M", chonM, giaM);
                CapNhatBienTheSize(spMoi, "L", chonL, giaL);
                data.SaveChanges();

                Session["Success"] = "Đã thêm món nước '" + spMoi.name + "' thành công.";
                return RedirectToAction("QuanLySanPham");
            }

            ViewBag.DsDanhMuc = new SelectList(
                data.categories.Where(dm => dm.is_active).OrderBy(dm => dm.name).ToList(),
                "id", "name", maDanhMuc
            );
            ViewBag.CoSizeS = chonS;
            ViewBag.CoSizeM = chonM;
            ViewBag.CoSizeL = chonL;
            ViewBag.GiaSizeS = giaS ?? 25000;
            ViewBag.GiaSizeM = giaM ?? 30000;
            ViewBag.GiaSizeL = giaL ?? 35000;
            return View(spMoi);
        }

        // Hiển thị form chỉnh sửa món nước kèm giá và trạng thái các size hiện có
        public ActionResult SuaSanPham(long id)
        {
            ViewBag.ActiveMenu = "SanPham";
            var sp = data.products.Include(p => p.product_variants).FirstOrDefault(p => p.id == id);
            if (sp == null)
            {
                Session["Error"] = "Không tìm thấy sản phẩm yêu cầu.";
                return RedirectToAction("QuanLySanPham");
            }

            ViewBag.DsDanhMuc = new SelectList(data.categories.OrderBy(dm => dm.name).ToList(), "id", "name", sp.category_id);

            var bienTheS = sp.product_variants.FirstOrDefault(v => v.size == "S");
            var bienTheM = sp.product_variants.FirstOrDefault(v => v.size == "M");
            var bienTheL = sp.product_variants.FirstOrDefault(v => v.size == "L");

            ViewBag.CoSizeS = bienTheS != null;
            ViewBag.CoSizeM = bienTheM != null;
            ViewBag.CoSizeL = bienTheL != null;
            ViewBag.GiaSizeS = bienTheS != null ? bienTheS.price : 0;
            ViewBag.GiaSizeM = bienTheM != null ? bienTheM.price : 0;
            ViewBag.GiaSizeL = bienTheL != null ? bienTheL.price : 0;

            return View(sp);
        }

        // Cập nhật thông tin món nước, ảnh mới và bảng giá size từ form
        [HttpPost]
        [ValidateAntiForgeryToken]
        // Cập nhật thông tin món nước, ảnh mới và bảng giá size từ form
        public ActionResult SuaSanPham(FormCollection fc, HttpPostedFileBase tepAnh)
        {
            ViewBag.ActiveMenu = "SanPham";
            long maSP = LayMaTuForm(fc, "id");
            var spCu = data.products.Include(p => p.product_variants).FirstOrDefault(p => p.id == maSP);
            if (spCu == null)
            {
                Session["Error"] = "Không tìm thấy sản phẩm.";
                return RedirectToAction("QuanLySanPham");
            }

            string tenSP = LayChuoiTuForm(fc, "tenSP");
            long maDanhMuc = LayMaTuForm(fc, "maDanhMuc");
            string moTa = LayChuoiTuForm(fc, "moTa");
            string duongDanAnh = LayChuoiTuForm(fc, "duongDanAnh");
            bool dangMoBan = LayTrangThaiTuForm(fc, "trangThaiBan");

            string[] dsSizeChon = fc.GetValues("sizeApDung") ?? new string[0];
            bool chonS = dsSizeChon.Contains("S");
            bool chonM = dsSizeChon.Contains("M");
            bool chonL = dsSizeChon.Contains("L");

            decimal? giaS = LaySoTienTuForm(fc, "giaSizeS");
            decimal? giaM = LaySoTienTuForm(fc, "giaSizeM");
            decimal? giaL = LaySoTienTuForm(fc, "giaSizeL");

            if (string.IsNullOrWhiteSpace(tenSP))
            {
                ModelState.AddModelError("name", "Tên món nước không được để trống.");
            }
            if (maDanhMuc <= 0)
            {
                ModelState.AddModelError("category_id", "Vui lòng chọn danh mục hợp lệ.");
            }

            if (ModelState.IsValid)
            {
                spCu.name = tenSP;
                spCu.category_id = maDanhMuc;
                spCu.description = moTa;
                spCu.is_active = dangMoBan;
                spCu.updated_at = DateTime.Now;

                string anhUpload = LuuAnhSanPham(tepAnh);
                if (!string.IsNullOrEmpty(anhUpload))
                {
                    spCu.image = anhUpload;
                }
                else if (!string.IsNullOrEmpty(duongDanAnh))
                {
                    spCu.image = duongDanAnh;
                }

                CapNhatBienTheSize(spCu, "S", chonS, giaS);
                CapNhatBienTheSize(spCu, "M", chonM, giaM);
                CapNhatBienTheSize(spCu, "L", chonL, giaL);

                data.SaveChanges();
                Session["Success"] = "Cập nhật sản phẩm '" + spCu.name + "' thành công.";
                return RedirectToAction("QuanLySanPham");
            }

            spCu.name = tenSP;
            spCu.category_id = maDanhMuc;
            spCu.description = moTa;
            spCu.is_active = dangMoBan;

            ViewBag.DsDanhMuc = new SelectList(data.categories.OrderBy(dm => dm.name).ToList(), "id", "name", maDanhMuc);
            ViewBag.CoSizeS = chonS;
            ViewBag.CoSizeM = chonM;
            ViewBag.CoSizeL = chonL;
            ViewBag.GiaSizeS = giaS ?? 0;
            ViewBag.GiaSizeM = giaM ?? 0;
            ViewBag.GiaSizeL = giaL ?? 0;
            return View(spCu);
        }

        // Xóa món nước nếu chưa có đơn hàng, hoặc chuyển sang tạm ngưng bán nếu đã phát sinh đơn
        [HttpPost]
        [ValidateAntiForgeryToken]
        // Xóa món nước nếu chưa có đơn hàng, hoặc chuyển sang tạm ngưng bán nếu đã phát sinh đơn
        public ActionResult XoaSanPham(FormCollection fc)
        {
            long id = LayMaTuForm(fc, "id");
            var sp = data.products.Include(p => p.product_variants).FirstOrDefault(p => p.id == id);
            if (sp != null)
            {
                var dsMaBienThe = sp.product_variants.Select(v => v.id).ToList();
                bool daCoDonHang = data.order_items.Any(ct => dsMaBienThe.Contains(ct.variant_id));

                if (daCoDonHang)
                {
                    sp.is_active = false;
                    sp.updated_at = DateTime.Now;
                    data.SaveChanges();
                    Session["Error"] = "Sản phẩm '" + sp.name + "' đã phát sinh đơn hàng trong quá khứ nên được chuyển sang tạm ngưng bán.";
                }
                else
                {
                    var dsBienThe = sp.product_variants.ToList();
                    foreach (var bienThe in dsBienThe)
                    {
                        data.product_variants.Remove(bienThe);
                    }
                    data.products.Remove(sp);
                    data.SaveChanges();
                    Session["Success"] = "Đã xóa món nước '" + sp.name + "' thành công.";
                }
            }
            return RedirectToAction("QuanLySanPham");
        }

        // Đổi nhanh trạng thái đang bán / tạm ngưng của món nước
        [HttpPost]
        [ValidateAntiForgeryToken]
        // Đổi nhanh trạng thái đang bán / tạm ngưng của món nước
        public ActionResult DoiTrangThaiSanPham(FormCollection fc)
        {
            long id = LayMaTuForm(fc, "id");
            var sp = data.products.Find(id);
            if (sp != null)
            {
                sp.is_active = !sp.is_active;
                sp.updated_at = DateTime.Now;
                data.SaveChanges();
                Session["Success"] = "Đã " + (sp.is_active ? "mở bán" : "tạm ngưng") + " món: " + sp.name;
            }
            return RedirectToAction("QuanLySanPham");
        }

        // Hiển thị danh sách danh mục món nước và lọc theo từ khóa
        public ActionResult QuanLyDanhMuc(string tuKhoa)
        {
            ViewBag.ActiveMenu = "DanhMuc";

            var truyVan = data.categories.Include(dm => dm.products).AsQueryable();
            if (!string.IsNullOrEmpty(tuKhoa))
            {
                string tim = tuKhoa.Trim().ToLower();
                truyVan = truyVan.Where(dm => dm.name.ToLower().Contains(tim));
            }

            var dsDanhMuc = truyVan.OrderBy(dm => dm.id).ToList();
            ViewBag.TuKhoa = tuKhoa;
            return View(dsDanhMuc);
        }

        // Thêm mới một danh mục sản phẩm từ form
        [HttpPost]
        [ValidateAntiForgeryToken]
        // Thêm mới một danh mục sản phẩm từ form
        public ActionResult ThemDanhMuc(FormCollection fc)
        {
            string tenDanhMuc = LayChuoiTuForm(fc, "tenDanhMuc");
            bool hoatDong = LayTrangThaiTuForm(fc, "hoatDong");

            if (string.IsNullOrWhiteSpace(tenDanhMuc))
            {
                Session["Error"] = "Tên danh mục không được để trống.";
                return RedirectToAction("QuanLyDanhMuc");
            }

            var dmMoi = new category
            {
                name = tenDanhMuc,
                is_active = hoatDong,
                created_at = DateTime.Now,
                updated_at = DateTime.Now
            };

            data.categories.Add(dmMoi);
            data.SaveChanges();
            Session["Success"] = "Thêm danh mục mới '" + dmMoi.name + "' thành công.";
            return RedirectToAction("QuanLyDanhMuc");
        }

        // Hiển thị form chỉnh sửa thông tin danh mục
        public ActionResult SuaDanhMuc(long id)
        {
            ViewBag.ActiveMenu = "DanhMuc";
            var dm = data.categories.Find(id);
            if (dm == null)
            {
                Session["Error"] = "Không tìm thấy danh mục.";
                return RedirectToAction("QuanLyDanhMuc");
            }
            return View(dm);
        }

        // Lưu cập nhật tên và trạng thái hiển thị danh mục
        [HttpPost]
        [ValidateAntiForgeryToken]
        // Lưu cập nhật tên và trạng thái hiển thị danh mục
        public ActionResult SuaDanhMuc(FormCollection fc)
        {
            ViewBag.ActiveMenu = "DanhMuc";
            long id = LayMaTuForm(fc, "id");
            var dmCu = data.categories.Find(id);
            if (dmCu == null)
            {
                Session["Error"] = "Không tìm thấy danh mục.";
                return RedirectToAction("QuanLyDanhMuc");
            }

            string tenDanhMuc = LayChuoiTuForm(fc, "tenDanhMuc");
            bool hoatDong = LayTrangThaiTuForm(fc, "hoatDong");

            if (string.IsNullOrWhiteSpace(tenDanhMuc))
            {
                ModelState.AddModelError("name", "Tên danh mục không được để trống.");
                dmCu.name = tenDanhMuc;
                dmCu.is_active = hoatDong;
                return View(dmCu);
            }

            dmCu.name = tenDanhMuc;
            dmCu.is_active = hoatDong;
            dmCu.updated_at = DateTime.Now;

            data.SaveChanges();
            Session["Success"] = "Cập nhật danh mục thành công.";
            return RedirectToAction("QuanLyDanhMuc");
        }

        // Xóa danh mục nếu chưa chứa món nước nào
        [HttpPost]
        [ValidateAntiForgeryToken]
        // Xóa danh mục nếu chưa chứa món nước nào
        public ActionResult XoaDanhMuc(FormCollection fc)
        {
            long id = LayMaTuForm(fc, "id");
            var dm = data.categories.Include(c => c.products).FirstOrDefault(c => c.id == id);
            if (dm != null)
            {
                if (dm.products.Count > 0)
                {
                    Session["Error"] = "Không thể xóa danh mục '" + dm.name + "' vì đang chứa " + dm.products.Count + " món nước.";
                }
                else
                {
                    data.categories.Remove(dm);
                    data.SaveChanges();
                    Session["Success"] = "Xóa danh mục '" + dm.name + "' thành công.";
                }
            }
            return RedirectToAction("QuanLyDanhMuc");
        }

        // Bật hoặc tắt hiển thị của danh mục
        [HttpPost]
        [ValidateAntiForgeryToken]
        // Bật hoặc tắt hiển thị của danh mục
        public ActionResult DoiTrangThaiDanhMuc(FormCollection fc)
        {
            long id = LayMaTuForm(fc, "id");
            var dm = data.categories.Find(id);
            if (dm != null)
            {
                dm.is_active = !dm.is_active;
                dm.updated_at = DateTime.Now;
                data.SaveChanges();
                Session["Success"] = "Đã cập nhật trạng thái danh mục: " + dm.name;
            }
            return RedirectToAction("QuanLyDanhMuc");
        }

        // Hiển thị danh sách đơn hàng và lọc theo trạng thái, mã đơn, tên hoặc số điện thoại
        public ActionResult QuanLyDonHang(string trangThai, string tuKhoa)
        {
            ViewBag.ActiveMenu = "DonHang";

            var truyVan = data.orders
                .Include(d => d.user)
                .Include(d => d.order_items)
                .AsQueryable();

            if (!string.IsNullOrEmpty(trangThai))
            {
                truyVan = truyVan.Where(d => d.order_status == trangThai);
            }

            if (!string.IsNullOrEmpty(tuKhoa))
            {
                string tim = tuKhoa.Trim().ToLower();
                long maTim;
                if (long.TryParse(tim, out maTim))
                {
                    truyVan = truyVan.Where(d => d.id == maTim || d.shipping_phone.Contains(tim));
                }
                else
                {
                    truyVan = truyVan.Where(d => d.shipping_name.ToLower().Contains(tim) || d.shipping_phone.Contains(tim));
                }
            }

            var dsDonHang = truyVan.OrderByDescending(d => d.created_at).ToList();

            ViewBag.TrangThai = trangThai;
            ViewBag.TuKhoa = tuKhoa;
            return View(dsDonHang);
        }

        // Hiển thị chi tiết món nước, topping và thông tin giao nhận của một đơn hàng
        public ActionResult ChiTietDonHang(long id)
        {
            ViewBag.ActiveMenu = "DonHang";

            var donHang = data.orders
                .Include(d => d.user)
                .Include(d => d.order_items.Select(ct => ct.product_variants.product))
                .Include(d => d.order_items.Select(ct => ct.order_item_toppings))
                .FirstOrDefault(d => d.id == id);

            if (donHang == null)
            {
                Session["Error"] = "Không tìm thấy đơn hàng #" + id;
                return RedirectToAction("QuanLyDonHang");
            }

            return View(donHang);
        }

        // Cập nhật tiến trình đơn hàng, thanh toán, đồng thời hoàn kho hoặc cộng điểm và ghi nhật ký
        [HttpPost]
        [ValidateAntiForgeryToken]
        // Cập nhật tiến trình đơn hàng, thanh toán, đồng thời hoàn kho hoặc cộng điểm và ghi nhật ký
        public ActionResult CapNhatTrangThaiDonHang(FormCollection fc)
        {
            long id = LayMaTuForm(fc, "id");
            string trangThaiDon = LayChuoiTuForm(fc, "trangThaiDon");
            string trangThaiThanhToan = LayChuoiTuForm(fc, "trangThaiThanhToan");

            var donHang = data.orders
                .Include(d => d.user)
                .FirstOrDefault(d => d.id == id);

            if (donHang == null)
            {
                Session["Error"] = "Không tìm thấy đơn hàng.";
                return RedirectToAction("QuanLyDonHang");
            }

            string trangThaiCu = donHang.order_status;
            donHang.order_status = trangThaiDon;
            donHang.payment_status = trangThaiThanhToan;
            donHang.updated_at = DateTime.Now;

            if (trangThaiCu != "cancelled" && trangThaiDon == "cancelled")
            {
                HoanKhoKhiHuyDon(donHang);
                if (trangThaiCu == "completed" && donHang.customer_id.HasValue && donHang.user != null)
                {
                    TruDiemThanhVien(donHang.user, donHang.final_total);
                }
            }
            else if (trangThaiCu != "completed" && trangThaiDon == "completed" && donHang.customer_id.HasValue && donHang.user != null)
            {
                CongDiemThanhVien(donHang.user, donHang.final_total);
            }

            GhiNhatKy(
                "ADMIN_UPDATE_ORDER_STATUS",
                string.Format("Admin cập nhật đơn #{0}: {1} sang {2}", donHang.id, trangThaiCu, trangThaiDon),
                "Order",
                donHang.id.ToString()
            );

            data.SaveChanges();
            Session["Success"] = "Đã cập nhật trạng thái đơn hàng #" + id + " thành công.";
            return RedirectToAction("ChiTietDonHang", new { id = id });
        }

        // Hiển thị trang hóa đơn bán lẻ để xem và in
        public ActionResult InHoaDon(long id)
        {
            var donHang = data.orders
                .Include(d => d.user)
                .Include(d => d.order_items.Select(ct => ct.product_variants.product))
                .Include(d => d.order_items.Select(ct => ct.order_item_toppings))
                .FirstOrDefault(d => d.id == id);

            if (donHang == null)
            {
                Session["Error"] = "Không tìm thấy hóa đơn.";
                return RedirectToAction("QuanLyDonHang");
            }

            return View(donHang);
        }

        // Hiển thị danh sách tất cả topping và nguyên liệu liên kết
        public ActionResult QuanLyTopping()
        {
            ViewBag.ActiveMenu = "Topping";
            var dsTopping = data.toppings.Include(tp => tp.ingredient).OrderBy(tp => tp.id).ToList();
            return View(dsTopping);
        }

        // Hiển thị form thêm topping mới
        public ActionResult ThemTopping()
        {
            ViewBag.ActiveMenu = "Topping";
            ViewBag.DsNguyenLieu = new SelectList(data.ingredients.OrderBy(nl => nl.name).ToList(), "id", "name");
            return View();
        }

        // Lưu thông tin topping mới và định lượng trừ kho từ form
        [HttpPost]
        [ValidateAntiForgeryToken]
        // Lưu thông tin topping mới và định lượng trừ kho từ form
        public ActionResult ThemTopping(FormCollection fc)
        {
            ViewBag.ActiveMenu = "Topping";

            string tenTopping = LayChuoiTuForm(fc, "tenTopping");
            decimal? giaBan = LaySoTienTuForm(fc, "giaBan");
            long maNguyenLieu = LayMaTuForm(fc, "maNguyenLieu");
            double? dinhLuong = LaySoThucTuForm(fc, "dinhLuong");
            bool hoatDong = LayTrangThaiTuForm(fc, "hoatDong");

            var tpMoi = new topping
            {
                name = tenTopping,
                price = giaBan ?? 0,
                ingredient_id = maNguyenLieu > 0 ? (long?)maNguyenLieu : null,
                amount_per_serving = dinhLuong,
                is_active = hoatDong
            };

            if (string.IsNullOrWhiteSpace(tenTopping))
            {
                ModelState.AddModelError("name", "Tên Topping không được để trống.");
            }

            if (ModelState.IsValid)
            {
                tpMoi.created_at = DateTime.Now;
                tpMoi.updated_at = DateTime.Now;
                data.toppings.Add(tpMoi);
                data.SaveChanges();
                Session["Success"] = "Thêm mới Topping '" + tpMoi.name + "' thành công.";
                return RedirectToAction("QuanLyTopping");
            }

            ViewBag.DsNguyenLieu = new SelectList(data.ingredients.OrderBy(nl => nl.name).ToList(), "id", "name", tpMoi.ingredient_id);
            return View(tpMoi);
        }

        // Hiển thị form chỉnh sửa topping
        public ActionResult SuaTopping(long id)
        {
            ViewBag.ActiveMenu = "Topping";
            var tp = data.toppings.Find(id);
            if (tp == null)
            {
                Session["Error"] = "Không tìm thấy Topping.";
                return RedirectToAction("QuanLyTopping");
            }

            ViewBag.DsNguyenLieu = new SelectList(data.ingredients.OrderBy(nl => nl.name).ToList(), "id", "name", tp.ingredient_id);
            return View(tp);
        }

        // Lưu cập nhật giá, nguyên liệu và định lượng của topping
        [HttpPost]
        [ValidateAntiForgeryToken]
        // Lưu cập nhật giá, nguyên liệu và định lượng của topping
        public ActionResult SuaTopping(FormCollection fc)
        {
            ViewBag.ActiveMenu = "Topping";
            long id = LayMaTuForm(fc, "id");
            var tpCu = data.toppings.Find(id);
            if (tpCu == null)
            {
                Session["Error"] = "Không tìm thấy Topping.";
                return RedirectToAction("QuanLyTopping");
            }

            string tenTopping = LayChuoiTuForm(fc, "tenTopping");
            decimal? giaBan = LaySoTienTuForm(fc, "giaBan");
            long maNguyenLieu = LayMaTuForm(fc, "maNguyenLieu");
            double? dinhLuong = LaySoThucTuForm(fc, "dinhLuong");
            bool hoatDong = LayTrangThaiTuForm(fc, "hoatDong");

            if (string.IsNullOrWhiteSpace(tenTopping))
            {
                ModelState.AddModelError("name", "Tên Topping không được để trống.");
                tpCu.name = tenTopping;
                tpCu.price = giaBan ?? tpCu.price;
                tpCu.ingredient_id = maNguyenLieu > 0 ? (long?)maNguyenLieu : null;
                tpCu.amount_per_serving = dinhLuong;
                tpCu.is_active = hoatDong;
                ViewBag.DsNguyenLieu = new SelectList(data.ingredients.OrderBy(nl => nl.name).ToList(), "id", "name", tpCu.ingredient_id);
                return View(tpCu);
            }

            tpCu.name = tenTopping;
            tpCu.price = giaBan ?? 0;
            tpCu.ingredient_id = maNguyenLieu > 0 ? (long?)maNguyenLieu : null;
            tpCu.amount_per_serving = dinhLuong;
            tpCu.is_active = hoatDong;
            tpCu.updated_at = DateTime.Now;

            data.SaveChanges();
            Session["Success"] = "Cập nhật Topping thành công.";
            return RedirectToAction("QuanLyTopping");
        }

        // Xóa topping nếu chưa từng được đặt, ngược lại chuyển sang tạm ẩn
        [HttpPost]
        [ValidateAntiForgeryToken]
        // Xóa topping nếu chưa từng được đặt, ngược lại chuyển sang tạm ẩn
        public ActionResult XoaTopping(FormCollection fc)
        {
            long id = LayMaTuForm(fc, "id");
            var tp = data.toppings.Find(id);
            if (tp != null)
            {
                bool daCoTrongDon = data.order_item_toppings.Any(ct => ct.topping_id == id);
                if (daCoTrongDon)
                {
                    tp.is_active = false;
                    tp.updated_at = DateTime.Now;
                    data.SaveChanges();
                    Session["Error"] = "Topping đã có trong đơn hàng trước đây nên được chuyển sang tạm ẩn.";
                }
                else
                {
                    data.toppings.Remove(tp);
                    data.SaveChanges();
                    Session["Success"] = "Đã xóa Topping '" + tp.name + "' thành công.";
                }
            }
            return RedirectToAction("QuanLyTopping");
        }

        // Bật hoặc tắt trạng thái phục vụ của topping
        [HttpPost]
        [ValidateAntiForgeryToken]
        // Bật hoặc tắt trạng thái phục vụ của topping
        public ActionResult DoiTrangThaiTopping(FormCollection fc)
        {
            long id = LayMaTuForm(fc, "id");
            var tp = data.toppings.Find(id);
            if (tp != null)
            {
                tp.is_active = !tp.is_active;
                tp.updated_at = DateTime.Now;
                data.SaveChanges();
                Session["Success"] = "Đã đổi trạng thái Topping: " + tp.name;
            }
            return RedirectToAction("QuanLyTopping");
        }

        // Hiển thị tồn kho nguyên liệu, lọc theo mức tồn và kèm lịch sử biến động gần đây
        public ActionResult QuanLyKho(string tuKhoa, string locTon)
        {
            ViewBag.ActiveMenu = "Kho";

            var truyVan = data.ingredients.AsQueryable();

            if (!string.IsNullOrEmpty(tuKhoa))
            {
                string tim = tuKhoa.Trim().ToLower();
                truyVan = truyVan.Where(nl => nl.name.ToLower().Contains(tim));
            }

            if (locTon == "low")
            {
                truyVan = truyVan.Where(nl => nl.stock_quantity <= nl.min_stock);
            }
            else if (locTon == "out")
            {
                truyVan = truyVan.Where(nl => nl.stock_quantity <= 0);
            }

            var dsNguyenLieu = truyVan.OrderBy(nl => nl.stock_quantity).ToList();

            var dsGiaoDichGanDay = data.inventory_transactions
                .Include(gd => gd.ingredient)
                .OrderByDescending(gd => gd.created_at)
                .Take(10)
                .ToList();

            ViewBag.DsGiaoDichKho = dsGiaoDichGanDay;
            ViewBag.TuKhoa = tuKhoa;
            ViewBag.LocTon = locTon;

            return View(dsNguyenLieu);
        }

        // Hiển thị form khai báo nguyên liệu mới
        public ActionResult ThemNguyenLieu()
        {
            ViewBag.ActiveMenu = "Kho";
            return View();
        }

        // Lưu thông tin nguyên liệu mới vào bảng ingredients
        [HttpPost]
        [ValidateAntiForgeryToken]
        // Lưu thông tin nguyên liệu mới vào bảng ingredients
        public ActionResult ThemNguyenLieu(FormCollection fc)
        {
            ViewBag.ActiveMenu = "Kho";

            string tenNguyenLieu = LayChuoiTuForm(fc, "tenNguyenLieu");
            string donVi = LayChuoiTuForm(fc, "donVi");
            string vaiTroTieuThu = LayChuoiTuForm(fc, "vaiTroTieuThu");
            double tonBanDau = LaySoThucTuForm(fc, "tonBanDau") ?? 0;
            double nguongAnToan = LaySoThucTuForm(fc, "nguongAnToan") ?? 0;

            var nlMoi = new ingredient
            {
                name = tenNguyenLieu,
                unit = donVi,
                consumption_role = string.IsNullOrEmpty(vaiTroTieuThu) ? "normal" : vaiTroTieuThu,
                stock_quantity = tonBanDau,
                min_stock = nguongAnToan
            };

            if (string.IsNullOrWhiteSpace(tenNguyenLieu))
            {
                ModelState.AddModelError("name", "Tên nguyên liệu không được để trống.");
            }
            if (string.IsNullOrWhiteSpace(donVi))
            {
                ModelState.AddModelError("unit", "Đơn vị tính không được để trống.");
            }

            if (ModelState.IsValid)
            {
                nlMoi.created_at = DateTime.Now;
                nlMoi.updated_at = DateTime.Now;
                data.ingredients.Add(nlMoi);
                data.SaveChanges();
                Session["Success"] = "Thêm mới nguyên liệu '" + nlMoi.name + "' thành công.";
                return RedirectToAction("QuanLyKho");
            }

            return View(nlMoi);
        }

        // Hiển thị form chỉnh sửa thông tin nguyên liệu
        public ActionResult SuaNguyenLieu(long id)
        {
            ViewBag.ActiveMenu = "Kho";
            var nl = data.ingredients.Find(id);
            if (nl == null)
            {
                Session["Error"] = "Không tìm thấy nguyên liệu.";
                return RedirectToAction("QuanLyKho");
            }
            return View(nl);
        }

        // Cập nhật tên, đơn vị tính, vai trò tiêu thụ và ngưỡng an toàn nguyên liệu
        [HttpPost]
        [ValidateAntiForgeryToken]
        // Cập nhật tên, đơn vị tính, vai trò tiêu thụ và ngưỡng an toàn nguyên liệu
        public ActionResult SuaNguyenLieu(FormCollection fc)
        {
            ViewBag.ActiveMenu = "Kho";
            long id = LayMaTuForm(fc, "id");
            var nlCu = data.ingredients.Find(id);
            if (nlCu == null)
            {
                Session["Error"] = "Không tìm thấy nguyên liệu.";
                return RedirectToAction("QuanLyKho");
            }

            string tenNguyenLieu = LayChuoiTuForm(fc, "tenNguyenLieu");
            string donVi = LayChuoiTuForm(fc, "donVi");
            string vaiTroTieuThu = LayChuoiTuForm(fc, "vaiTroTieuThu");
            double nguongAnToan = LaySoThucTuForm(fc, "nguongAnToan") ?? nlCu.min_stock;

            if (string.IsNullOrWhiteSpace(tenNguyenLieu) || string.IsNullOrWhiteSpace(donVi))
            {
                Session["Error"] = "Vui lòng nhập đầy đủ tên và đơn vị tính.";
                nlCu.name = tenNguyenLieu;
                nlCu.unit = donVi;
                nlCu.min_stock = nguongAnToan;
                return View(nlCu);
            }

            nlCu.name = tenNguyenLieu;
            nlCu.unit = donVi;
            nlCu.min_stock = nguongAnToan;
            nlCu.consumption_role = string.IsNullOrEmpty(vaiTroTieuThu) ? "normal" : vaiTroTieuThu;
            nlCu.updated_at = DateTime.Now;

            data.SaveChanges();
            Session["Success"] = "Cập nhật nguyên liệu thành công.";
            return RedirectToAction("QuanLyKho");
        }

        // Cộng thêm số lượng tồn kho và ghi nhận phiếu nhập kho thủ công
        [HttpPost]
        [ValidateAntiForgeryToken]
        // Cộng thêm số lượng tồn kho và ghi nhận phiếu nhập kho thủ công
        public ActionResult NhapKho(FormCollection fc)
        {
            long maNguyenLieu = LayMaTuForm(fc, "maNguyenLieu");
            double soLuong = LaySoThucTuForm(fc, "soLuong") ?? 0;
            decimal? donGia = LaySoTienTuForm(fc, "donGia");
            string ghiChu = LayChuoiTuForm(fc, "ghiChu");

            var nl = data.ingredients.Find(maNguyenLieu);
            if (nl != null && soLuong > 0)
            {
                nl.stock_quantity += soLuong;
                nl.updated_at = DateTime.Now;

                decimal tongTien = (decimal)soLuong * (donGia ?? 0);

                data.inventory_transactions.Add(new inventory_transactions
                {
                    ingredient_id = maNguyenLieu,
                    quantity_changed = soLuong,
                    unit_cost = donGia,
                    total_cost = tongTien,
                    transaction_type = "import_manual",
                    note = string.IsNullOrEmpty(ghiChu) ? "Nhập kho thủ công định lượng" : ghiChu,
                    created_at = DateTime.Now
                });

                data.SaveChanges();
                Session["Success"] = "Nhập thêm " + soLuong + " " + nl.unit + " cho '" + nl.name + "' thành công.";
            }
            else
            {
                Session["Error"] = "Số lượng nhập kho phải lớn hơn 0.";
            }
            return RedirectToAction("QuanLyKho");
        }

        // Hiển thị danh sách mã khuyến mãi (voucher)
        public ActionResult QuanLyVoucher()
        {
            ViewBag.ActiveMenu = "Voucher";
            var dsVoucher = data.vouchers.OrderByDescending(v => v.id).ToList();
            return View(dsVoucher);
        }

        // Hiển thị form tạo mã voucher mới
        public ActionResult ThemVoucher()
        {
            ViewBag.ActiveMenu = "Voucher";
            return View();
        }

        // Kiểm tra trùng mã và lưu mã khuyến mãi mới từ form
        [HttpPost]
        [ValidateAntiForgeryToken]
        // Kiểm tra trùng mã và lưu mã khuyến mãi mới từ form
        public ActionResult ThemVoucher(FormCollection fc)
        {
            ViewBag.ActiveMenu = "Voucher";

            string maCode = LayChuoiTuForm(fc, "maCode").ToUpper();
            string tenChuongTrinh = LayChuoiTuForm(fc, "tenChuongTrinh");
            string loaiGiam = LayChuoiTuForm(fc, "loaiGiam");
            int giaTriGiam = LaySoNguyenTuForm(fc, "giaTriGiam") ?? 0;
            int? giamToiDa = LaySoNguyenTuForm(fc, "giamToiDa");
            int donToiThieu = LaySoNguyenTuForm(fc, "donToiThieu") ?? 0;
            string hangYeuCau = LayChuoiTuForm(fc, "hangYeuCau");
            int? gioiHanLuot = LaySoNguyenTuForm(fc, "gioiHanLuot");
            bool hoatDong = LayTrangThaiTuForm(fc, "hoatDong");

            DateTime? hanDung = null;
            DateTime ngayDocDuoc;
            if (DateTime.TryParse(LayChuoiTuForm(fc, "hanDung"), out ngayDocDuoc))
            {
                hanDung = ngayDocDuoc;
            }

            var vcMoi = new voucher
            {
                code = maCode,
                name = tenChuongTrinh,
                discount_type = string.IsNullOrEmpty(loaiGiam) ? "percent" : loaiGiam,
                discount_value = giaTriGiam,
                max_discount = giamToiDa,
                min_order_value = donToiThieu,
                required_tier = string.IsNullOrEmpty(hangYeuCau) ? null : hangYeuCau,
                usage_limit = gioiHanLuot,
                expires_at = hanDung,
                is_active = hoatDong
            };

            if (string.IsNullOrWhiteSpace(maCode))
            {
                ModelState.AddModelError("code", "Mã voucher không được để trống.");
            }
            else if (data.vouchers.Any(v => v.code == maCode))
            {
                ModelState.AddModelError("code", "Mã voucher này đã tồn tại trong hệ thống.");
            }

            if (string.IsNullOrWhiteSpace(tenChuongTrinh))
            {
                ModelState.AddModelError("name", "Tên chương trình khuyến mãi không được để trống.");
            }

            if (ModelState.IsValid)
            {
                vcMoi.used_count = 0;
                vcMoi.created_at = DateTime.Now;
                vcMoi.updated_at = DateTime.Now;

                data.vouchers.Add(vcMoi);
                data.SaveChanges();
                Session["Success"] = "Tạo mã voucher mới '" + vcMoi.code + "' thành công.";
                return RedirectToAction("QuanLyVoucher");
            }

            return View(vcMoi);
        }

        // Hiển thị form chỉnh sửa mã voucher
        public ActionResult SuaVoucher(long id)
        {
            ViewBag.ActiveMenu = "Voucher";
            var vc = data.vouchers.Find(id);
            if (vc == null)
            {
                Session["Error"] = "Không tìm thấy voucher.";
                return RedirectToAction("QuanLyVoucher");
            }
            return View(vc);
        }

        // Lưu thay đổi mức giảm, điều kiện áp dụng và hạn dùng voucher
        [HttpPost]
        [ValidateAntiForgeryToken]
        // Lưu thay đổi mức giảm, điều kiện áp dụng và hạn dùng voucher
        public ActionResult SuaVoucher(FormCollection fc)
        {
            ViewBag.ActiveMenu = "Voucher";
            long id = LayMaTuForm(fc, "id");
            var vcCu = data.vouchers.Find(id);
            if (vcCu == null)
            {
                Session["Error"] = "Không tìm thấy voucher.";
                return RedirectToAction("QuanLyVoucher");
            }

            string tenChuongTrinh = LayChuoiTuForm(fc, "tenChuongTrinh");
            string loaiGiam = LayChuoiTuForm(fc, "loaiGiam");
            int giaTriGiam = LaySoNguyenTuForm(fc, "giaTriGiam") ?? 0;
            int? giamToiDa = LaySoNguyenTuForm(fc, "giamToiDa");
            int donToiThieu = LaySoNguyenTuForm(fc, "donToiThieu") ?? 0;
            string hangYeuCau = LayChuoiTuForm(fc, "hangYeuCau");
            int? gioiHanLuot = LaySoNguyenTuForm(fc, "gioiHanLuot");
            bool hoatDong = LayTrangThaiTuForm(fc, "hoatDong");

            DateTime? hanDung = null;
            DateTime ngayDocDuoc;
            if (DateTime.TryParse(LayChuoiTuForm(fc, "hanDung"), out ngayDocDuoc))
            {
                hanDung = ngayDocDuoc;
            }

            if (string.IsNullOrWhiteSpace(tenChuongTrinh))
            {
                ModelState.AddModelError("name", "Tên chương trình không được để trống.");
                vcCu.name = tenChuongTrinh;
                return View(vcCu);
            }

            vcCu.name = tenChuongTrinh;
            vcCu.discount_type = string.IsNullOrEmpty(loaiGiam) ? "percent" : loaiGiam;
            vcCu.discount_value = giaTriGiam;
            vcCu.max_discount = giamToiDa;
            vcCu.min_order_value = donToiThieu;
            vcCu.required_tier = string.IsNullOrEmpty(hangYeuCau) ? null : hangYeuCau;
            vcCu.usage_limit = gioiHanLuot;
            vcCu.expires_at = hanDung;
            vcCu.is_active = hoatDong;
            vcCu.updated_at = DateTime.Now;

            data.SaveChanges();
            Session["Success"] = "Cập nhật mã voucher '" + vcCu.code + "' thành công.";
            return RedirectToAction("QuanLyVoucher");
        }

        // Xóa mã voucher khỏi hệ thống
        [HttpPost]
        [ValidateAntiForgeryToken]
        // Xóa mã voucher khỏi hệ thống
        public ActionResult XoaVoucher(FormCollection fc)
        {
            long id = LayMaTuForm(fc, "id");
            var vc = data.vouchers.Find(id);
            if (vc != null)
            {
                data.vouchers.Remove(vc);
                data.SaveChanges();
                Session["Success"] = "Xóa mã voucher thành công.";
            }
            return RedirectToAction("QuanLyVoucher");
        }

        // Khóa hoặc mở lại mã voucher
        [HttpPost]
        [ValidateAntiForgeryToken]
        // Khóa hoặc mở lại mã voucher
        public ActionResult DoiTrangThaiVoucher(FormCollection fc)
        {
            long id = LayMaTuForm(fc, "id");
            var vc = data.vouchers.Find(id);
            if (vc != null)
            {
                vc.is_active = !vc.is_active;
                vc.updated_at = DateTime.Now;
                data.SaveChanges();
                Session["Success"] = "Đã đổi trạng thái mã voucher: " + vc.code;
            }
            return RedirectToAction("QuanLyVoucher");
        }

        // Hiển thị danh sách tài khoản người dùng và lọc theo vai trò hoặc từ khóa
        public ActionResult QuanLyNguoiDung(string vaiTro, string tuKhoa)
        {
            ViewBag.ActiveMenu = "NguoiDung";

            var truyVan = data.users.AsQueryable();

            if (!string.IsNullOrEmpty(vaiTro))
            {
                truyVan = truyVan.Where(nd => nd.role == vaiTro);
            }

            if (!string.IsNullOrEmpty(tuKhoa))
            {
                string tim = tuKhoa.Trim().ToLower();
                truyVan = truyVan.Where(nd => nd.name.ToLower().Contains(tim) || nd.email.ToLower().Contains(tim) || nd.phone.Contains(tim));
            }

            var dsNguoiDung = truyVan.OrderByDescending(nd => nd.id).ToList();

            ViewBag.VaiTroHienTai = vaiTro;
            ViewBag.TuKhoa = tuKhoa;

            return View(dsNguoiDung);
        }

        // Hiển thị form tạo tài khoản nhân sự nội bộ
        public ActionResult ThemNhanVien()
        {
            ViewBag.ActiveMenu = "NguoiDung";
            return View();
        }

        // Kiểm tra email và tạo tài khoản nhân viên mới (admin, pos, kho, staff)
        [HttpPost]
        [ValidateAntiForgeryToken]
        // Kiểm tra email và tạo tài khoản nhân viên mới (admin, pos, kho, staff)
        public ActionResult ThemNhanVien(FormCollection fc)
        {
            ViewBag.ActiveMenu = "NguoiDung";

            string hoTen = LayChuoiTuForm(fc, "hoTen");
            string email = LayChuoiTuForm(fc, "email");
            string matKhau = fc["matKhau"] ?? "";
            string soDienThoai = LayChuoiTuForm(fc, "soDienThoai");
            string vaiTro = LayChuoiTuForm(fc, "vaiTro");

            var ndMoi = new user
            {
                name = hoTen,
                email = email,
                password = matKhau,
                phone = soDienThoai,
                role = string.IsNullOrEmpty(vaiTro) ? "pos" : vaiTro
            };

            if (string.IsNullOrWhiteSpace(hoTen))
            {
                ModelState.AddModelError("name", "Họ và tên không được để trống.");
            }
            if (string.IsNullOrWhiteSpace(email))
            {
                ModelState.AddModelError("email", "Email không được để trống.");
            }
            else if (data.users.Any(x => x.email == email))
            {
                ModelState.AddModelError("email", "Email này đã được sử dụng.");
            }

            if (string.IsNullOrWhiteSpace(matKhau))
            {
                ModelState.AddModelError("password", "Mật khẩu không được để trống.");
            }

            if (ModelState.IsValid)
            {
                ndMoi.status = true;
                ndMoi.points = 0;
                ndMoi.tier = "Đồng";
                ndMoi.created_at = DateTime.Now;
                ndMoi.updated_at = DateTime.Now;

                data.users.Add(ndMoi);
                data.SaveChanges();
                Session["Success"] = "Tạo tài khoản nhân sự '" + ndMoi.name + "' thành công.";
                return RedirectToAction("QuanLyNguoiDung", new { vaiTro = ndMoi.role });
            }

            return View(ndMoi);
        }

        // Hiển thị form chỉnh sửa hồ sơ và phân quyền tài khoản
        public ActionResult SuaNguoiDung(long id)
        {
            ViewBag.ActiveMenu = "NguoiDung";
            var nd = data.users.Find(id);
            if (nd == null)
            {
                Session["Error"] = "Không tìm thấy người dùng.";
                return RedirectToAction("QuanLyNguoiDung");
            }
            return View(nd);
        }

        // Cập nhật thông tin tài khoản, vai trò, hạng điểm và mật khẩu mới nếu có
        [HttpPost]
        [ValidateAntiForgeryToken]
        // Cập nhật thông tin tài khoản, vai trò, hạng điểm và mật khẩu mới nếu có
        public ActionResult SuaNguoiDung(FormCollection fc)
        {
            ViewBag.ActiveMenu = "NguoiDung";
            long id = LayMaTuForm(fc, "id");
            var ndCu = data.users.Find(id);
            if (ndCu == null)
            {
                Session["Error"] = "Không tìm thấy người dùng.";
                return RedirectToAction("QuanLyNguoiDung");
            }

            string hoTen = LayChuoiTuForm(fc, "hoTen");
            string soDienThoai = LayChuoiTuForm(fc, "soDienThoai");
            string matKhauMoi = fc["matKhauMoi"] ?? "";
            string vaiTro = LayChuoiTuForm(fc, "vaiTro");
            string hang = LayChuoiTuForm(fc, "hangThanhVien");
            int? soDiem = LaySoNguyenTuForm(fc, "diemTichLuy");
            bool hoatDong = LayTrangThaiTuForm(fc, "hoatDong");

            if (string.IsNullOrWhiteSpace(hoTen))
            {
                ModelState.AddModelError("name", "Họ tên không được để trống.");
                ndCu.name = hoTen;
                return View(ndCu);
            }

            ndCu.name = hoTen;
            ndCu.phone = soDienThoai;
            if (!string.IsNullOrEmpty(vaiTro)) ndCu.role = vaiTro;
            ndCu.status = hoatDong;
            if (soDiem.HasValue) ndCu.points = soDiem.Value;
            if (!string.IsNullOrEmpty(hang)) ndCu.tier = hang;
            ndCu.updated_at = DateTime.Now;

            if (!string.IsNullOrWhiteSpace(matKhauMoi))
            {
                ndCu.password = matKhauMoi;
            }

            data.SaveChanges();
            Session["Success"] = "Cập nhật thông tin tài khoản '" + ndCu.name + "' thành công.";
            return RedirectToAction("QuanLyNguoiDung");
        }

        // Khóa hoặc mở khóa tài khoản người dùng
        [HttpPost]
        [ValidateAntiForgeryToken]
        // Khóa hoặc mở khóa tài khoản người dùng
        public ActionResult DoiTrangThaiNguoiDung(FormCollection fc)
        {
            long id = LayMaTuForm(fc, "id");
            var nd = data.users.Find(id);
            if (nd != null)
            {
                nd.status = !nd.status;
                nd.updated_at = DateTime.Now;
                data.SaveChanges();
                Session["Success"] = (nd.status ? "Đã mở khóa tài khoản: " : "Đã khóa tài khoản: ") + nd.name;
            }
            return RedirectToAction("QuanLyNguoiDung");
        }

        // Hiển thị 150 bản ghi nhật ký kiểm toán gần nhất và lọc theo nhóm sự kiện, từ khóa
        public ActionResult NhatKyHeThong(string nhomSuKien, string tuKhoa)
        {
            ViewBag.ActiveMenu = "NhatKy";
            ViewBag.NhomSuKien = nhomSuKien;
            ViewBag.TuKhoa = tuKhoa;

            var truyVan = data.audit_logs.Include(nk => nk.user).AsQueryable();

            if (!string.IsNullOrWhiteSpace(nhomSuKien))
            {
                string maNhom = nhomSuKien.Trim().ToUpper();
                truyVan = truyVan.Where(nk => nk.action != null && nk.action.ToUpper().StartsWith(maNhom));
            }

            if (!string.IsNullOrWhiteSpace(tuKhoa))
            {
                string tim = tuKhoa.Trim().ToLower();
                truyVan = truyVan.Where(nk =>
                    (nk.user_email != null && nk.user_email.ToLower().Contains(tim)) ||
                    (nk.description != null && nk.description.ToLower().Contains(tim)) ||
                    (nk.action != null && nk.action.ToLower().Contains(tim)) ||
                    (nk.target_id != null && nk.target_id.Contains(tim)));
            }

            var dsNhatKy = truyVan.OrderByDescending(nk => nk.id).Take(150).ToList();
            return View(dsNhatKy);
        }
    }
}
