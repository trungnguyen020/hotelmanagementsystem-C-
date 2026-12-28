using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using HotelManagement.DAL.Repositories;
using HotelManagement.Models.Entities;
using Serilog;

namespace HotelManagement.BLL.Services
{
    public class AuthService : IAuthService
    {
        // Ngưỡng khóa tài khoản - chỉnh theo yêu cầu đề bài nếu rubric có quy định số khác.
        private const int SoLanSaiToiDa = 10;

        // Giá trị đúng theo CK_TaiKhoan_TrangThai trong script SQL (giữ nguyên dấu).
        private const string TrangThaiHoatDong = "Hoạt động";
        private const string TrangThaiKhoa = "Khóa";

        private readonly IUnitOfWork _uow;
        private readonly IEmailService? _emailService;

        // Lưu OTP quên mật khẩu theo IdTaikhoan (static để dùng chung giữa các Scoped AuthService)
        private static readonly ConcurrentDictionary<int, OtpEntry> _otpStore = new();

        private sealed class OtpEntry
        {
            public string MaOtp { get; init; } = string.Empty;
            public DateTime ExpiresAt { get; init; }
            public DateTime LastSentAt { get; init; }
            public int FailedAttempts { get; set; }
        }

        public AuthService(IUnitOfWork uow, IEmailService? emailService = null)
        {
            _uow = uow;
            _emailService = emailService;
        }

        public async Task<KetQuaDangNhap> DangNhapAsync(string tenDangNhap, string matKhau)
        {
            if (string.IsNullOrWhiteSpace(tenDangNhap) || string.IsNullOrWhiteSpace(matKhau))
            {
                Log.Warning("[AuthService] Đăng nhập thất bại: Thiếu tên đăng nhập hoặc mật khẩu.");
                return TaoKetQua(TrangThaiDangNhap.SaiTenDangNhapHoacMatKhau,
                    "Vui lòng nhập đầy đủ tên đăng nhập và mật khẩu.");
            }

            // Dùng bản có Include VaiTro/NhanSu, KHÔNG AsNoTracking - vì cần Update lại
            // SolanSaimatkhau/Trangthai trong cùng 1 DbContext khi xác thực sai.
            var taiKhoan = await _uow.TaiKhoanRepository.GetByTenDangNhapKemVaiTroAsync(tenDangNhap.Trim());

            if (taiKhoan is null)
            {
                Log.Warning("[AuthService] Đăng nhập thất bại: Tài khoản '{Username}' không tồn tại.", tenDangNhap.Trim());
                return TaoKetQua(TrangThaiDangNhap.SaiTenDangNhapHoacMatKhau, "Sai tên đăng nhập hoặc mật khẩu.");
            }

            // Kiểm tra xem có phải tài khoản Admin hoặc Khách hàng không (cả 2 đều miễn trừ khóa tự động)
            bool laAdmin = string.Equals(taiKhoan.TenDangnhap, "admin", StringComparison.OrdinalIgnoreCase)
                || string.Equals(taiKhoan.IdVaitroNavigation?.TenVaitro, "Admin", StringComparison.OrdinalIgnoreCase);
            bool laKhachHang = taiKhoan.IdKhachhang.HasValue
                || string.Equals(taiKhoan.IdVaitroNavigation?.TenVaitro, "KhachHang", StringComparison.OrdinalIgnoreCase);

            if (taiKhoan.Trangthai == TrangThaiKhoa)
            {
                if (laAdmin || laKhachHang)
                {
                    // Tự động mở khóa bảo vệ nếu tài khoản Admin hoặc Khách hàng vô tình bị khóa trước đó
                    taiKhoan.Trangthai = TrangThaiHoatDong;
                    taiKhoan.SolanSaimatkhau = 0;
                    _uow.TaiKhoanRepository.Update(taiKhoan);
                    await _uow.SaveChangesAsync();
                    Log.Information("[AuthService] Tự động kích hoạt lại tài khoản '{Username}'.", taiKhoan.TenDangnhap);
                }
                else
                {
                    Log.Warning("[AuthService] Đăng nhập thất bại: Tài khoản '{Username}' đang bị khóa.", taiKhoan.TenDangnhap);
                    return TaoKetQua(TrangThaiDangNhap.TaiKhoanBiKhoa,
                        $"Tài khoản đã bị khóa do nhập sai mật khẩu quá {SoLanSaiToiDa} lần. Vui lòng liên hệ Admin.");
                }
            }

            bool matKhauDung = false;
            try
            {
                matKhauDung = BCrypt.Net.BCrypt.Verify(matKhau, taiKhoan.MatkhauHash);
            }
            catch (Exception ex)
            {
                // Nếu hash trong DB không phải chuẩn BCrypt hoặc bị lỗi cấu trúc salt
                Log.Warning(ex, "[AuthService] Không thể verify hash mật khẩu cho tài khoản '{Username}'.", taiKhoan.TenDangnhap);
                matKhauDung = false;
            }

            if (!matKhauDung)
            {
                // Tài khoản Admin và Khách hàng được miễn trừ cơ chế tự khóa tài khoản
                if (laAdmin || laKhachHang)
                {
                    Log.Warning("[AuthService] Tài khoản '{Username}' nhập sai mật khẩu. Miễn trừ cơ chế khóa tài khoản.", taiKhoan.TenDangnhap);
                    return TaoKetQua(TrangThaiDangNhap.SaiTenDangNhapHoacMatKhau, "Sai mật khẩu.");
                }

                taiKhoan.SolanSaimatkhau++;

                bool viBiKhoa = taiKhoan.SolanSaimatkhau >= SoLanSaiToiDa;
                if (viBiKhoa)
                    taiKhoan.Trangthai = TrangThaiKhoa;

                _uow.TaiKhoanRepository.Update(taiKhoan);
                await _uow.SaveChangesAsync();

                if (viBiKhoa)
                {
                    Log.Warning("[AuthService] Tài khoản '{Username}' bị khóa do nhập sai mật khẩu {Max} lần liên tiếp.", taiKhoan.TenDangnhap, SoLanSaiToiDa);
                    return TaoKetQua(TrangThaiDangNhap.TaiKhoanBiKhoa,
                        $"Sai mật khẩu {SoLanSaiToiDa} lần liên tiếp. Tài khoản đã bị khóa.");
                }

                Log.Warning("[AuthService] Tài khoản '{Username}' nhập sai mật khẩu (Lần {Count}/{Max}).", taiKhoan.TenDangnhap, taiKhoan.SolanSaimatkhau, SoLanSaiToiDa);
                return TaoKetQua(TrangThaiDangNhap.SaiTenDangNhapHoacMatKhau,
                    $"Sai mật khẩu. Còn {SoLanSaiToiDa - taiKhoan.SolanSaimatkhau} lần thử trước khi bị khóa.");
            }

            // Đăng nhập thành công: reset số lần sai nếu trước đó có sai
            if (taiKhoan.SolanSaimatkhau > 0)
            {
                taiKhoan.SolanSaimatkhau = 0;
                _uow.TaiKhoanRepository.Update(taiKhoan);
                await _uow.SaveChangesAsync();
            }

            await GhiNhatKyAsync(taiKhoan.IdTaikhoan, "Đăng nhập");

            Log.Information("[AuthService] Đăng nhập thành công: '{Username}' - Vai trò: '{Role}'", taiKhoan.TenDangnhap, taiKhoan.IdVaitroNavigation?.TenVaitro ?? "Chưa rõ");

            return new KetQuaDangNhap
            {
                TrangThai = TrangThaiDangNhap.ThanhCong,
                TaiKhoan = taiKhoan,
                ThongBao = "Đăng nhập thành công."
            };
        }

        public async Task DangXuatAsync(int idTaiKhoan)
        {
            Log.Information("[AuthService] Đăng xuất tài khoản ID: {IdTaiKhoan}", idTaiKhoan);
            await GhiNhatKyAsync(idTaiKhoan, "Đăng xuất");
        }

        public string HashMatKhau(string matKhauTho)
            => BCrypt.Net.BCrypt.HashPassword(matKhauTho);

        public async Task<(bool Success, string Message)> DoiMatKhauAsync(int idTaiKhoan, string matKhauCu, string matKhauMoi)
        {
            if (string.IsNullOrWhiteSpace(matKhauCu))
                return (false, "Vui lòng nhập mật khẩu hiện tại.");

            if (string.IsNullOrWhiteSpace(matKhauMoi))
                return (false, "Vui lòng nhập mật khẩu mới.");

            if (matKhauMoi.Length < 6)
                return (false, "Mật khẩu mới phải có độ dài tối thiểu 6 ký tự.");

            var taiKhoan = await _uow.TaiKhoanRepository.GetByIdAsync(idTaiKhoan);
            if (taiKhoan == null)
            {
                Log.Warning("[AuthService] Đổi mật khẩu thất bại: Không tìm thấy tài khoản ID {IdTaiKhoan}", idTaiKhoan);
                return (false, "Tài khoản không tồn tại.");
            }

            bool matKhauDung = false;
            try
            {
                matKhauDung = BCrypt.Net.BCrypt.Verify(matKhauCu, taiKhoan.MatkhauHash);
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "[AuthService] Không thể verify hash mật khẩu cũ cho tài khoản '{Username}'.", taiKhoan.TenDangnhap);
                matKhauDung = false;
            }

            if (!matKhauDung)
            {
                Log.Warning("[AuthService] Đổi mật khẩu thất bại cho tài khoản '{Username}': Mật khẩu hiện tại không chính xác.", taiKhoan.TenDangnhap);
                return (false, "Mật khẩu hiện tại không chính xác.");
            }

            // Kiểm tra mật khẩu mới phải khác mật khẩu hiện tại (DCKLTTQ-110)
            bool trungMatKhauCu = false;
            try
            {
                trungMatKhauCu = BCrypt.Net.BCrypt.Verify(matKhauMoi, taiKhoan.MatkhauHash);
            }
            catch
            {
                trungMatKhauCu = false;
            }

            if (trungMatKhauCu)
            {
                return (false, "Mật khẩu mới phải khác mật khẩu hiện tại.");
            }

            taiKhoan.MatkhauHash = HashMatKhau(matKhauMoi);
            taiKhoan.UpdatedAt = DateTime.Now;
            _uow.TaiKhoanRepository.Update(taiKhoan);
            await _uow.SaveChangesAsync();

            // Ghi nhật ký vào NhatKyHoatDong (DCKLTTQ-110)
            await GhiNhatKyAsync(idTaiKhoan, "Đổi mật khẩu");

            Log.Information("[AuthService] Đổi mật khẩu thành công cho tài khoản '{Username}'.", taiKhoan.TenDangnhap);
            return (true, "Đổi mật khẩu thành công!");
        }

        public async Task<(bool Success, string Message)> DangKyKhachHangAsync(HotelManagement.BLL.DTOs.KhachHangDangKyDto dto)
        {
            if (dto == null)
                return (false, "Dữ liệu đăng ký không hợp lệ.");

            // 1. Kiểm tra không được để trống
            if (string.IsNullOrWhiteSpace(dto.HoTen) ||
                string.IsNullOrWhiteSpace(dto.Cccd) ||
                string.IsNullOrWhiteSpace(dto.Sdt) ||
                string.IsNullOrWhiteSpace(dto.Email) ||
                string.IsNullOrWhiteSpace(dto.TenDangNhap) ||
                string.IsNullOrWhiteSpace(dto.MatKhau) ||
                string.IsNullOrWhiteSpace(dto.XacNhanMatKhau))
            {
                return (false, "Vui lòng nhập đầy đủ tất cả các trường thông tin bắt buộc.");
            }

            string hoTen = dto.HoTen.Trim();
            string cccd = dto.Cccd.Trim();
            string sdt = dto.Sdt.Trim();
            string email = dto.Email.Trim();
            string tenDangNhap = dto.TenDangNhap.Trim();
            string matKhau = dto.MatKhau;
            string xacNhanMatKhau = dto.XacNhanMatKhau;

            // 2. Validate định dạng
            if (!System.Text.RegularExpressions.Regex.IsMatch(cccd, @"^\d{12}$"))
                return (false, "CCCD phải gồm đúng 12 chữ số.");

            if (!System.Text.RegularExpressions.Regex.IsMatch(sdt, @"^0\d{9,10}$"))
                return (false, "Số điện thoại phải bắt đầu bằng số 0 và gồm 10 hoặc 11 chữ số.");

            if (!System.Text.RegularExpressions.Regex.IsMatch(email, @"^[^@\s]+@[^@\s]+\.[^@\s]+$"))
                return (false, "Địa chỉ email không đúng định dạng.");

            if (tenDangNhap.Length < 3 || tenDangNhap.Length > 50 || tenDangNhap.Any(char.IsWhiteSpace))
                return (false, "Tên đăng nhập phải từ 3–50 ký tự và không chứa khoảng trắng.");

            if (matKhau.Length < 6)
                return (false, "Mật khẩu phải có độ dài tối thiểu 6 ký tự.");

            if (matKhau != xacNhanMatKhau)
                return (false, "Mật khẩu và xác nhận mật khẩu không khớp.");

            try
            {
                // 3. Kiểm tra tên đăng nhập trước
                var taiKhoanTonTai = await _uow.TaiKhoanRepository.GetByTenDangNhapAsync(tenDangNhap);
                if (taiKhoanTonTai != null)
                {
                    Log.Warning("[AuthService] Đăng ký khách hàng thất bại: Tên đăng nhập '{Username}' đã tồn tại.", tenDangNhap);
                    return (false, "Tên đăng nhập đã được sử dụng. Vui lòng chọn tên đăng nhập khác.");
                }

                // Lấy vai trò "KhachHang"
                var dsVaiTro = await _uow.VaiTroRepository.FindAsync(v => v.TenVaitro == "KhachHang");
                var vaiTroKhachHang = dsVaiTro.FirstOrDefault();
                if (vaiTroKhachHang == null)
                {
                    Log.Error("[AuthService] Không tìm thấy vai trò 'KhachHang' trong cơ sở dữ liệu.");
                    return (false, "Hệ thống chưa cấu hình vai trò Khách hàng. Vui lòng liên hệ quản trị viên.");
                }

                // 4. Kiểm tra CCCD trong bảng KhachHang
                var dsKhachHangCccd = await _uow.KhachHangRepository.FindAsync(k => k.Cccd == cccd);
                var khachHangCu = dsKhachHangCccd.FirstOrDefault();

                int idKhachHangMucTieu;

                await _uow.BeginTransactionAsync();

                if (khachHangCu != null)
                {
                    // Đã có hồ sơ khách hàng cũ (ví dụ do lễ tân tạo khi đặt phòng qua điện thoại)
                    // Kiểm tra xem khách hàng này ĐÃ CÓ TÀI KHOẢN chưa
                    var dsTaiKhoanCu = await _uow.TaiKhoanRepository.FindAsync(t => t.IdKhachhang == khachHangCu.IdKhachhang);
                    if (dsTaiKhoanCu.Any())
                    {
                        await _uow.RollbackTransactionAsync();
                        Log.Warning("[AuthService] Đăng ký thất bại: Khách hàng CCCD '{Cccd}' đã có tài khoản liên kết.", cccd);
                        return (false, "Thông tin không khớp với hồ sơ đã có, vui lòng liên hệ lễ tân để được hỗ trợ.");
                    }

                    // Xác thực 2 yếu tố: SĐT nhập vào phải khớp với SĐT đã lưu trong hồ sơ cũ
                    if (!string.Equals(khachHangCu.Sdt.Trim(), sdt, StringComparison.OrdinalIgnoreCase))
                    {
                        await _uow.RollbackTransactionAsync();
                        Log.Warning("[AuthService] Đăng ký thất bại: SĐT '{Sdt}' không khớp với hồ sơ CCCD '{Cccd}'.", sdt, cccd);
                        // Không tiết lộ CCCD đúng nhưng SĐT sai để đảm bảo bảo mật
                        return (false, "Thông tin không khớp với hồ sơ đã có, vui lòng liên hệ lễ tân để được hỗ trợ.");
                    }

                    // Khớp SĐT -> Liên kết trực tiếp tài khoản mới vào hồ sơ KhachHang cũ
                    idKhachHangMucTieu = khachHangCu.IdKhachhang;

                    // Cập nhật bổ sung Email nếu hồ sơ cũ chưa có hoặc thay đổi (có kiểm tra trùng)
                    if (string.IsNullOrWhiteSpace(khachHangCu.Email) ||
                        !string.Equals(khachHangCu.Email.Trim(), email, StringComparison.OrdinalIgnoreCase))
                    {
                        var trungEmailCu = await _uow.KhachHangRepository.FindAsync(
                            k => k.Email.ToLower() == email.ToLower() && k.IdKhachhang != khachHangCu.IdKhachhang);
                        if (trungEmailCu.Any())
                        {
                            await _uow.RollbackTransactionAsync();
                            return (false, "Địa chỉ email này đã được sử dụng bởi một khách hàng khác.");
                        }

                        khachHangCu.Email = email;
                        khachHangCu.UpdatedAt = DateTime.Now;
                        _uow.KhachHangRepository.Update(khachHangCu);
                        await _uow.SaveChangesAsync();
                    }
                }
                else
                {
                    // Kiểm tra trùng email với khách hàng đã tồn tại
                    var trungEmailMoi = await _uow.KhachHangRepository.FindAsync(
                        k => k.Email.ToLower() == email.ToLower());
                    if (trungEmailMoi.Any())
                    {
                        await _uow.RollbackTransactionAsync();
                        return (false, "Địa chỉ email này đã được sử dụng bởi một khách hàng khác.");
                    }

                    // CCCD chưa tồn tại -> Tạo mới bản ghi KhachHang
                    var khachHangMoi = new KhachHang
                    {
                        Ten = hoTen,
                        Cccd = cccd,
                        Sdt = sdt,
                        Email = email,
                        CreatedAt = DateTime.Now
                    };

                    await _uow.KhachHangRepository.AddAsync(khachHangMoi);
                    await _uow.SaveChangesAsync(); // Cần lưu để SQL Server sinh IdKhachhang (Identity)
                    idKhachHangMucTieu = khachHangMoi.IdKhachhang;
                }

                // Tạo TaiKhoan gắn với idKhachHangMucTieu
                var taiKhoanMoi = new TaiKhoan
                {
                    TenDangnhap = tenDangNhap,
                    MatkhauHash = HashMatKhau(matKhau),
                    IdNhansu = null,
                    IdKhachhang = idKhachHangMucTieu,
                    IdVaitro = vaiTroKhachHang.IdVaitro,
                    Trangthai = TrangThaiHoatDong,
                    SolanSaimatkhau = 0,
                    CreatedAt = DateTime.Now
                };

                await _uow.TaiKhoanRepository.AddAsync(taiKhoanMoi);
                await _uow.SaveChangesAsync();

                await _uow.CommitTransactionAsync();

                Log.Information("[AuthService] Đăng ký tài khoản khách hàng thành công: Username '{Username}', KhachHang ID: {IdKhachHang} (Khách cũ liên kết: {IsKhachCu})",
                    tenDangNhap, idKhachHangMucTieu, khachHangCu != null);

                return (true, khachHangCu != null 
                    ? "Đăng ký thành công! Hệ thống đã liên kết tài khoản với hồ sơ và lịch sử đặt phòng trước đây của bạn." 
                    : "Đăng ký tài khoản khách hàng thành công.");
            }
            catch (Exception ex)
            {
                await _uow.RollbackTransactionAsync();
                Log.Error(ex, "[AuthService] Lỗi ngoại lệ khi đăng ký tài khoản khách hàng '{Username}': {Message}", tenDangNhap, ex.Message);
                return (false, "Đã xảy ra lỗi trong quá trình đăng ký. Vui lòng thử lại sau.");
            }
        }

        public async Task<(bool Success, string Message)> GuiOtpQuenMatKhauKhachHangAsync(string tenDangNhap)
        {
            if (string.IsNullOrWhiteSpace(tenDangNhap))
                return (false, "Vui lòng nhập tên đăng nhập tài khoản khách hàng.");

            string username = tenDangNhap.Trim();

            var taiKhoan = await _uow.TaiKhoanRepository.GetByTenDangNhapKemVaiTroAsync(username);
            if (taiKhoan == null)
                return (false, "Không tìm thấy tài khoản với tên đăng nhập này.");

            bool laKhachHang = taiKhoan.IdKhachhang.HasValue ||
                               string.Equals(taiKhoan.IdVaitroNavigation?.TenVaitro, "KhachHang", StringComparison.OrdinalIgnoreCase);
            if (!laKhachHang || !taiKhoan.IdKhachhang.HasValue)
            {
                return (false, "Chức năng quên mật khẩu qua Gmail chỉ áp dụng cho tài khoản Khách hàng. Nhân sự vui lòng liên hệ Quản trị viên để đặt lại mật khẩu.");
            }

            var khachHang = await _uow.KhachHangRepository.GetByIdAsync(taiKhoan.IdKhachhang.Value);
            if (khachHang == null || string.IsNullOrWhiteSpace(khachHang.Email))
                return (false, "Hồ sơ khách hàng chưa có Gmail/Email đã đăng ký để nhận mã OTP.");

            string emailHoSo = khachHang.Email.Trim();

            if (_emailService == null)
                return (false, "Dịch vụ gửi email chưa được cấu hình trong hệ thống.");

            if (_otpStore.TryGetValue(taiKhoan.IdTaikhoan, out var existing))
            {
                double giayConLai = (existing.LastSentAt.AddSeconds(60) - DateTime.UtcNow).TotalSeconds;
                if (giayConLai > 0)
                {
                    return (false, $"Vui lòng chờ {Math.Ceiling(giayConLai)} giây trước khi yêu cầu gửi lại mã OTP.");
                }
            }

            string maOtp = RandomNumberGenerator.GetInt32(100000, 1000000).ToString("D6");
            var now = DateTime.UtcNow;
            var entry = new OtpEntry
            {
                MaOtp = maOtp,
                ExpiresAt = now.AddMinutes(5),
                LastSentAt = now,
                FailedAttempts = 0
            };

            _otpStore[taiKhoan.IdTaikhoan] = entry;

            string tieuDe = "[Khách sạn] Mã OTP đặt lại mật khẩu tài khoản";
            string noiDungHtml = $@"
                <div style='font-family:Segoe UI,Arial,sans-serif;max-width:520px;margin:auto;border:1px solid #DAD2C6;border-radius:8px;padding:24px;background:#FFFFFF;'>
                    <h2 style='color:#8C6239;margin-top:0;'>Yêu cầu đặt lại mật khẩu</h2>
                    <p>Xin chào <strong>{System.Net.WebUtility.HtmlEncode(khachHang.Ten)}</strong>,</p>
                    <p>Bạn vừa yêu cầu đặt lại mật khẩu cho tài khoản khách hàng <strong>{System.Net.WebUtility.HtmlEncode(username)}</strong>.</p>
                    <p>Mã xác thực OTP của bạn là:</p>
                    <div style='font-size:28px;font-weight:bold;letter-spacing:6px;color:#5C3E22;background:#F4EBDD;padding:14px;text-align:center;border-radius:6px;margin:16px 0;'>
                        {maOtp}
                    </div>
                    <p style='color:#6A6259;font-size:13px;'>Mã có hiệu lực trong <strong>5 phút</strong>. Vui lòng không chia sẻ mã này cho bất kỳ ai.</p>
                    <hr style='border:none;border-top:1px solid #E9E3D9;margin:16px 0;' />
                    <p style='color:#9A9187;font-size:12px;margin-bottom:0;'>Hệ thống Quản lý Khách sạn</p>
                </div>";

            var emailResult = await _emailService.GuiEmailAsync(emailHoSo, tieuDe, noiDungHtml);
            if (!emailResult.ThanhCong)
            {
                _otpStore.TryRemove(taiKhoan.IdTaikhoan, out _);
                return (false, $"Không thể gửi email OTP qua Gmail: {emailResult.LyDoLoi ?? "Lỗi kết nối SMTP"}");
            }

            Log.Information("[AuthService] Đã gửi OTP qua Gmail tới '{Email}' cho tài khoản khách hàng '{Username}' (ID={Id}).",
                emailHoSo, username, taiKhoan.IdTaikhoan);

            return (true, $"Đã gửi mã OTP tới Gmail đã đăng ký ({AnBotEmail(emailHoSo)}). Vui lòng kiểm tra hộp thư (kể cả mục Spam).");
        }

        public async Task<(bool Success, string Message)> DatLaiMatKhauBangOtpAsync(
            string tenDangNhap, string maOtp, string matKhauMoi)
        {
            if (string.IsNullOrWhiteSpace(tenDangNhap))
                return (false, "Vui lòng nhập tên đăng nhập.");

            if (string.IsNullOrWhiteSpace(maOtp) || maOtp.Trim().Length != 6)
                return (false, "Vui lòng nhập đầy đủ mã OTP gồm 6 chữ số.");

            if (string.IsNullOrWhiteSpace(matKhauMoi) || matKhauMoi.Length < 6)
                return (false, "Mật khẩu mới phải có ít nhất 6 ký tự.");

            string username = tenDangNhap.Trim();
            string otpClean = maOtp.Trim();

            var taiKhoan = await _uow.TaiKhoanRepository.GetByTenDangNhapKemVaiTroAsync(username);
            if (taiKhoan == null)
                return (false, "Không tìm thấy tài khoản.");

            bool laKhachHang = taiKhoan.IdKhachhang.HasValue ||
                               string.Equals(taiKhoan.IdVaitroNavigation?.TenVaitro, "KhachHang", StringComparison.OrdinalIgnoreCase);
            if (!laKhachHang || !taiKhoan.IdKhachhang.HasValue)
                return (false, "Chức năng này chỉ áp dụng cho tài khoản Khách hàng.");

            if (!_otpStore.TryGetValue(taiKhoan.IdTaikhoan, out var entry))
                return (false, "Chưa có mã OTP hợp lệ hoặc mã OTP đã hết hạn. Vui lòng yêu cầu gửi mã mới.");

            if (DateTime.UtcNow > entry.ExpiresAt)
            {
                _otpStore.TryRemove(taiKhoan.IdTaikhoan, out _);
                return (false, "Mã OTP đã hết hạn (quá 5 phút). Vui lòng yêu cầu gửi mã mới.");
            }

            if (!string.Equals(entry.MaOtp, otpClean, StringComparison.Ordinal))
            {
                entry.FailedAttempts++;
                if (entry.FailedAttempts >= 5)
                {
                    _otpStore.TryRemove(taiKhoan.IdTaikhoan, out _);
                    return (false, "Bạn đã nhập sai mã OTP quá 5 lần. Vui lòng yêu cầu gửi lại mã OTP mới.");
                }
                return (false, $"Mã OTP không chính xác (còn {5 - entry.FailedAttempts} lần thử).");
            }

            try
            {
                taiKhoan.MatkhauHash = HashMatKhau(matKhauMoi);
                taiKhoan.SolanSaimatkhau = 0;
                taiKhoan.Trangthai = TrangThaiHoatDong;
                taiKhoan.UpdatedAt = DateTime.Now;

                _uow.TaiKhoanRepository.Update(taiKhoan);
                await _uow.SaveChangesAsync();

                _otpStore.TryRemove(taiKhoan.IdTaikhoan, out _);

                await GhiNhatKyAsync(taiKhoan.IdTaikhoan, "Đổi mật khẩu");
                Log.Information("[AuthService] Đặt lại mật khẩu qua Gmail OTP thành công cho khách hàng '{Username}' (ID={Id}).",
                    username, taiKhoan.IdTaikhoan);

                return (true, "Đặt lại mật khẩu thành công! Bạn có thể đăng nhập bằng mật khẩu mới ngay bây giờ.");
            }
            catch (Exception ex)
            {
                Log.Error(ex, "[AuthService] Lỗi khi đặt lại mật khẩu qua Gmail OTP cho '{Username}': {Message}", username, ex.Message);
                return (false, "Đã xảy ra lỗi khi cập nhật mật khẩu mới. Vui lòng thử lại.");
            }
        }

        private static string AnBotEmail(string email)
        {
            int atIndex = email.IndexOf('@');
            if (atIndex <= 2) return email;
            return email.Substring(0, 2) + new string('*', Math.Min(4, atIndex - 2)) + email.Substring(atIndex);
        }

        private async Task GhiNhatKyAsync(int idTaiKhoan, string hanhDong)
        {
            try
            {
                var nhatKy = new NhatKyHoatDong
                {
                    IdTaikhoan = idTaiKhoan,
                    Hanhdong = hanhDong,
                    Thoigian = DateTime.Now
                };

                await _uow.NhatKyHoatDongRepository.AddAsync(nhatKy);
                await _uow.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "[AuthService] Không thể ghi nhật ký hoạt động '{HanhDong}' cho tài khoản ID {IdTaiKhoan}.", hanhDong, idTaiKhoan);
            }
        }

        private static KetQuaDangNhap TaoKetQua(TrangThaiDangNhap trangThai, string thongBao)
            => new() { TrangThai = trangThai, ThongBao = thongBao };
    }
}