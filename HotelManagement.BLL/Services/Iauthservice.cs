using HotelManagement.Models.Entities;

namespace HotelManagement.BLL.Services
{
    /// <summary>Lý do/kết quả của 1 lần thử đăng nhập - Form đăng nhập dựa vào đây để hiển thị thông báo phù hợp.</summary>
    public enum TrangThaiDangNhap
    {
        ThanhCong,
        SaiTenDangNhapHoacMatKhau,
        TaiKhoanBiKhoa
    }

    /// <summary>Kết quả trả về cho Form đăng nhập sau khi gọi IAuthService.DangNhapAsync.</summary>
    public class KetQuaDangNhap
    {
        public TrangThaiDangNhap TrangThai { get; set; }

        /// <summary>Chỉ có giá trị khi TrangThai == ThanhCong. Đã Include sẵn NhanSu + VaiTro để Form dùng ngay
        /// cho việc ẩn/hiện menu theo vai trò, không cần query lại.</summary>
        public TaiKhoan? TaiKhoan { get; set; }

        public string ThongBao { get; set; } = string.Empty;
    }

    public interface IAuthService
    {
        /// <summary>
        /// Xác thực tên đăng nhập/mật khẩu. Tự động tăng SolanSaimatkhau khi sai và khóa tài khoản
        /// khi đạt ngưỡng tối đa; tự reset về 0 khi đăng nhập thành công.
        /// </summary>
        Task<KetQuaDangNhap> DangNhapAsync(string tenDangNhap, string matKhau);

        /// <summary>Băm mật khẩu bằng BCrypt - dùng khi Admin tạo tài khoản mới hoặc đổi mật khẩu.</summary>
        string HashMatKhau(string matKhauTho);

        /// <summary>Ghi nhật ký "Đăng xuất" cho tài khoản - gọi khi Form chính xử lý sự kiện đăng xuất.</summary>
        Task DangXuatAsync(int idTaiKhoan);

        /// <summary>Người dùng tự đổi mật khẩu của mình.</summary>
        Task<(bool Success, string Message)> DoiMatKhauAsync(int idTaiKhoan, string matKhauCu, string matKhauMoi);

        /// <summary>
        /// Đăng ký tài khoản khách hàng mới (DCKLTTQ-106).
        /// Tạo đồng thời bản ghi KhachHang và TaiKhoan tương ứng trong 1 transaction an toàn.
        /// </summary>
        Task<(bool Success, string Message)> DangKyKhachHangAsync(HotelManagement.BLL.DTOs.KhachHangDangKyDto dto);

        /// <summary>
        /// Gửi mã OTP qua SMS để khách hàng đặt lại mật khẩu khi quên mật khẩu.
        /// Chỉ áp dụng cho tài khoản Khách hàng (không áp dụng cho Admin/Lễ tân).
        /// </summary>
        Task<(bool Success, string Message, string? DemoOtp)> GuiOtpQuenMatKhauKhachHangAsync(string tenDangNhap, string soDienThoai);

        /// <summary>
        /// Xác thực mã OTP SMS và đặt lại mật khẩu mới cho tài khoản khách hàng.
        /// </summary>
        Task<(bool Success, string Message)> DatLaiMatKhauBangOtpAsync(string tenDangNhap, string soDienThoai, string maOtp, string matKhauMoi);
    }
}