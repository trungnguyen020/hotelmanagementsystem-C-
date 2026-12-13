using System;
using System.Drawing;
using System.Windows.Forms;
using HotelManagement.BLL.Services;
using Microsoft.Extensions.DependencyInjection;

namespace HotelManagement.Forms
{
    public class FormQuenMatKhauKhachHang : Form
    {
        private readonly TextBox _txtTenDangNhap = new();
        private readonly Button _btnGuiOtp = new();

        private readonly TextBox _txtMaOtp = new();
        private readonly TextBox _txtMatKhauMoi = new();
        private readonly TextBox _txtXacNhanMatKhau = new();
        private readonly CheckBox _chkHienMatKhau = new();

        private readonly Label _lblThongBao = new();
        private readonly Button _btnXacNhan = new();
        private readonly Button _btnDong = new();

        private readonly System.Windows.Forms.Timer _cooldownTimer = new();
        private int _cooldownSeconds = 0;

        public string? TenDangNhapDaDatLai { get; private set; }

        public FormQuenMatKhauKhachHang(string? tenDangNhapMacDinh = null)
        {
            Text = "Quên mật khẩu — Khách hàng";
            Size = new Size(540, 495);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            AutoScaleMode = AutoScaleMode.Dpi;
            AppTheme.ApplyFormStyle(this);

            var lblTitle = new Label
            {
                Text = "QUÊN MẬT KHẨU KHÁCH HÀNG",
                Font = AppTheme.FontHeader,
                ForeColor = AppTheme.PrimaryActive,
                Location = new Point(24, 18),
                Size = new Size(480, 32),
                TextAlign = ContentAlignment.MiddleLeft
            };

            var lblSub = new Label
            {
                Text = "Hệ thống sẽ tự động gửi mã OTP tới Gmail đã đăng ký của tài khoản Khách hàng.",
                Font = AppTheme.FontSmall,
                ForeColor = AppTheme.TextSecondary,
                Location = new Point(24, 50),
                Size = new Size(480, 22)
            };

            // Bước 1: Nhập Tên đăng nhập & gửi OTP về Gmail đã đăng ký
            var grpBuoc1 = new GroupBox
            {
                Text = "Bước 1: Nhập tên đăng nhập & nhận mã OTP qua Gmail",
                Font = AppTheme.FontBodyBold,
                ForeColor = AppTheme.PrimaryActive,
                BackColor = AppTheme.Surface,
                Location = new Point(24, 82),
                Size = new Size(476, 112)
            };

            var lblUser = new Label { Text = "Tên đăng nhập (*):", Location = new Point(16, 32), AutoSize = true, Font = AppTheme.FontBody, ForeColor = AppTheme.TextPrimary };
            StyleInput(_txtTenDangNhap, new Point(165, 28), 290, 0);
            if (!string.IsNullOrWhiteSpace(tenDangNhapMacDinh))
                _txtTenDangNhap.Text = tenDangNhapMacDinh.Trim();

            _btnGuiOtp.Text = "Gửi mã OTP về Gmail";
            _btnGuiOtp.Size = new Size(200, 34);
            _btnGuiOtp.Location = new Point(255, 66);
            _btnGuiOtp.TabIndex = 1;
            AppTheme.ApplyPrimaryButton(_btnGuiOtp);
            _btnGuiOtp.Click += BtnGuiOtp_Click;

            grpBuoc1.Controls.AddRange(new Control[] { lblUser, _txtTenDangNhap, _btnGuiOtp });
            AppTheme.AlignInputAfterLabel(lblUser, _txtTenDangNhap, 10);
            _txtTenDangNhap.Width = 455 - _txtTenDangNhap.Left;

            // Bước 2: Nhập OTP & Mật khẩu mới
            var grpBuoc2 = new GroupBox
            {
                Text = "Bước 2: Nhập mã OTP từ Gmail & mật khẩu mới",
                Font = AppTheme.FontBodyBold,
                ForeColor = AppTheme.PrimaryActive,
                BackColor = AppTheme.Surface,
                Location = new Point(24, 204),
                Size = new Size(476, 168)
            };

            var lblOtp = new Label { Text = "Mã OTP (6 số) (*):", Location = new Point(16, 30), AutoSize = true, Font = AppTheme.FontBody, ForeColor = AppTheme.TextPrimary };
            StyleInput(_txtMaOtp, new Point(165, 26), 160, 2);
            _txtMaOtp.MaxLength = 6;

            var lblMkMoi = new Label { Text = "Mật khẩu mới (*):", Location = new Point(16, 68), AutoSize = true, Font = AppTheme.FontBody, ForeColor = AppTheme.TextPrimary };
            StyleInput(_txtMatKhauMoi, new Point(165, 64), 290, 3);
            _txtMatKhauMoi.UseSystemPasswordChar = true;

            var lblXacNhan = new Label { Text = "Xác nhận MK (*):", Location = new Point(16, 106), AutoSize = true, Font = AppTheme.FontBody, ForeColor = AppTheme.TextPrimary };
            StyleInput(_txtXacNhanMatKhau, new Point(165, 102), 290, 4);
            _txtXacNhanMatKhau.UseSystemPasswordChar = true;

            _chkHienMatKhau.Text = "Hiện mật khẩu";
            AppTheme.ApplyCheckBox(_chkHienMatKhau);
            _chkHienMatKhau.Font = AppTheme.FontSmall;
            _chkHienMatKhau.ForeColor = AppTheme.TextSecondary;
            _chkHienMatKhau.Location = new Point(165, 136);
            _chkHienMatKhau.AutoSize = true;
            _chkHienMatKhau.TabIndex = 5;
            _chkHienMatKhau.CheckedChanged += (s, e) =>
            {
                bool show = _chkHienMatKhau.Checked;
                _txtMatKhauMoi.UseSystemPasswordChar = !show;
                _txtXacNhanMatKhau.UseSystemPasswordChar = !show;
            };

            grpBuoc2.Controls.AddRange(new Control[]
            {
                lblOtp, _txtMaOtp,
                lblMkMoi, _txtMatKhauMoi,
                lblXacNhan, _txtXacNhanMatKhau,
                _chkHienMatKhau
            });
            AppTheme.AlignInputAfterLabel(lblOtp, _txtMaOtp, 10);
            _txtMaOtp.Width = Math.Min(180, 455 - _txtMaOtp.Left);
            AppTheme.AlignInputAfterLabel(lblMkMoi, _txtMatKhauMoi, 10);
            _txtMatKhauMoi.Width = 455 - _txtMatKhauMoi.Left;
            AppTheme.AlignInputAfterLabel(lblXacNhan, _txtXacNhanMatKhau, 10);
            _txtXacNhanMatKhau.Width = 455 - _txtXacNhanMatKhau.Left;

            _lblThongBao.Location = new Point(24, 378);
            _lblThongBao.Size = new Size(476, 34);
            _lblThongBao.Font = AppTheme.FontSmallBold;
            _lblThongBao.ForeColor = AppTheme.StatusDangerText;
            _lblThongBao.TextAlign = ContentAlignment.MiddleCenter;

            _btnXacNhan.Text = "Đặt lại mật khẩu";
            _btnXacNhan.Size = new Size(180, 36);
            _btnXacNhan.Location = new Point(204, 418);
            _btnXacNhan.TabIndex = 6;
            AppTheme.ApplyPrimaryButton(_btnXacNhan);
            _btnXacNhan.Click += BtnXacNhan_Click;

            _btnDong.Text = "Đóng";
            _btnDong.Size = new Size(104, 36);
            _btnDong.Location = new Point(396, 418);
            _btnDong.TabIndex = 7;
            AppTheme.ApplySecondaryButton(_btnDong);
            _btnDong.Click += (s, e) => Close();

            Controls.AddRange(new Control[]
            {
                lblTitle, lblSub, grpBuoc1, grpBuoc2, _lblThongBao, _btnXacNhan, _btnDong
            });

            AcceptButton = _btnXacNhan;
            CancelButton = _btnDong;

            _cooldownTimer.Interval = 1000;
            _cooldownTimer.Tick += CooldownTimer_Tick;
        }

        private static void StyleInput(TextBox txt, Point location, int width, int tabIndex)
        {
            txt.Location = location;
            txt.Size = new Size(width, 28);
            txt.TabIndex = tabIndex;
            txt.BorderStyle = BorderStyle.FixedSingle;
            txt.Font = AppTheme.FontBody;
            txt.BackColor = AppTheme.Surface;
            txt.ForeColor = AppTheme.TextPrimary;
        }

        private void CooldownTimer_Tick(object? sender, EventArgs e)
        {
            _cooldownSeconds--;
            if (_cooldownSeconds <= 0)
            {
                _cooldownTimer.Stop();
                _btnGuiOtp.Enabled = true;
                _btnGuiOtp.Text = "Gửi lại mã OTP";
            }
            else
            {
                _btnGuiOtp.Text = $"Gửi lại ({_cooldownSeconds}s)";
            }
        }

        private async void BtnGuiOtp_Click(object? sender, EventArgs e)
        {
            _lblThongBao.Text = string.Empty;
            string username = _txtTenDangNhap.Text.Trim();

            if (string.IsNullOrWhiteSpace(username))
            {
                _lblThongBao.ForeColor = AppTheme.StatusDangerText;
                _lblThongBao.Text = "Vui lòng nhập tên đăng nhập tài khoản khách hàng.";
                _txtTenDangNhap.Focus();
                return;
            }

            _btnGuiOtp.Enabled = false;
            _btnGuiOtp.Text = "Đang gửi Gmail...";

            try
            {
                using var scope = Program.ServiceProvider.CreateScope();
                var authService = scope.ServiceProvider.GetRequiredService<IAuthService>();

                var (success, message) = await authService.GuiOtpQuenMatKhauKhachHangAsync(username);
                if (!success)
                {
                    _lblThongBao.ForeColor = AppTheme.StatusDangerText;
                    _lblThongBao.Text = message;
                    _btnGuiOtp.Enabled = true;
                    _btnGuiOtp.Text = "Gửi mã OTP về Gmail";
                    return;
                }

                _lblThongBao.ForeColor = AppTheme.StatusSuccessText;
                _lblThongBao.Text = message;

                _cooldownSeconds = 60;
                _btnGuiOtp.Text = $"Gửi lại ({_cooldownSeconds}s)";
                _cooldownTimer.Start();
                _txtMaOtp.Focus();
            }
            catch (Exception ex)
            {
                _lblThongBao.ForeColor = AppTheme.StatusDangerText;
                _lblThongBao.Text = "Lỗi khi gửi OTP: " + ex.Message;
                _btnGuiOtp.Enabled = true;
                _btnGuiOtp.Text = "Gửi mã OTP về Gmail";
            }
        }

        private async void BtnXacNhan_Click(object? sender, EventArgs e)
        {
            _lblThongBao.Text = string.Empty;

            string username = _txtTenDangNhap.Text.Trim();
            string otp = _txtMaOtp.Text.Trim();
            string mkMoi = _txtMatKhauMoi.Text;
            string xacNhan = _txtXacNhanMatKhau.Text;

            if (string.IsNullOrWhiteSpace(username))
            {
                _lblThongBao.ForeColor = AppTheme.StatusDangerText;
                _lblThongBao.Text = "Vui lòng nhập tên đăng nhập.";
                return;
            }

            if (otp.Length != 6)
            {
                _lblThongBao.ForeColor = AppTheme.StatusDangerText;
                _lblThongBao.Text = "Vui lòng nhập đủ mã OTP gồm 6 chữ số.";
                _txtMaOtp.Focus();
                return;
            }

            if (mkMoi.Length < 6)
            {
                _lblThongBao.ForeColor = AppTheme.StatusDangerText;
                _lblThongBao.Text = "Mật khẩu mới phải có ít nhất 6 ký tự.";
                _txtMatKhauMoi.Focus();
                return;
            }

            if (!string.Equals(mkMoi, xacNhan, StringComparison.Ordinal))
            {
                _lblThongBao.ForeColor = AppTheme.StatusDangerText;
                _lblThongBao.Text = "Mật khẩu xác nhận không khớp.";
                _txtXacNhanMatKhau.Focus();
                return;
            }

            _btnXacNhan.Enabled = false;
            try
            {
                using var scope = Program.ServiceProvider.CreateScope();
                var authService = scope.ServiceProvider.GetRequiredService<IAuthService>();

                var (success, message) = await authService.DatLaiMatKhauBangOtpAsync(username, otp, mkMoi);
                if (!success)
                {
                    _lblThongBao.ForeColor = AppTheme.StatusDangerText;
                    _lblThongBao.Text = message;
                    return;
                }

                TenDangNhapDaDatLai = username;
                MessageBox.Show(message, "Đặt lại mật khẩu thành công",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (Exception ex)
            {
                _lblThongBao.ForeColor = AppTheme.StatusDangerText;
                _lblThongBao.Text = "Lỗi hệ thống: " + ex.Message;
            }
            finally
            {
                _btnXacNhan.Enabled = true;
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _cooldownTimer.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
