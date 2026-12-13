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
        private readonly TextBox _txtSdt = new();
        private readonly Button _btnGuiOtp = new();
        private readonly Panel _pnlSmsDemo = new();
        private readonly Label _lblSmsDemo = new();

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
            Size = new Size(540, 585);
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
                Text = "Xác minh qua tin nhắn SMS OTP để đặt lại mật khẩu tài khoản Khách hàng.",
                Font = AppTheme.FontSmall,
                ForeColor = AppTheme.TextSecondary,
                Location = new Point(24, 50),
                Size = new Size(480, 22)
            };

            // Bước 1: Thông tin nhận SMS OTP
            var grpBuoc1 = new GroupBox
            {
                Text = "Bước 1: Xác minh tài khoản & nhận mã OTP qua SMS",
                Font = AppTheme.FontBodyBold,
                ForeColor = AppTheme.PrimaryActive,
                BackColor = AppTheme.Surface,
                Location = new Point(24, 82),
                Size = new Size(476, 152)
            };

            var lblUser = new Label { Text = "Tên đăng nhập (*):", Location = new Point(16, 30), AutoSize = true, Font = AppTheme.FontBody, ForeColor = AppTheme.TextPrimary };
            StyleInput(_txtTenDangNhap, new Point(165, 26), 290, 0);
            if (!string.IsNullOrWhiteSpace(tenDangNhapMacDinh))
                _txtTenDangNhap.Text = tenDangNhapMacDinh.Trim();

            var lblSdt = new Label { Text = "Số điện thoại (*):", Location = new Point(16, 68), AutoSize = true, Font = AppTheme.FontBody, ForeColor = AppTheme.TextPrimary };
            StyleInput(_txtSdt, new Point(165, 64), 290, 1);

            _btnGuiOtp.Text = "Gửi mã OTP SMS";
            _btnGuiOtp.Size = new Size(180, 34);
            _btnGuiOtp.Location = new Point(275, 104);
            _btnGuiOtp.TabIndex = 2;
            AppTheme.ApplyPrimaryButton(_btnGuiOtp);
            _btnGuiOtp.Click += BtnGuiOtp_Click;

            grpBuoc1.Controls.AddRange(new Control[] { lblUser, _txtTenDangNhap, lblSdt, _txtSdt, _btnGuiOtp });
            AppTheme.AlignInputAfterLabel(lblUser, _txtTenDangNhap, 10);
            _txtTenDangNhap.Width = 455 - _txtTenDangNhap.Left;
            AppTheme.AlignInputAfterLabel(lblSdt, _txtSdt, 10);
            _txtSdt.Width = 455 - _txtSdt.Left;

            // Banner hiển thị SMS mô phỏng (nếu hệ thống chưa nối cổng SMS thật)
            _pnlSmsDemo.Location = new Point(24, 242);
            _pnlSmsDemo.Size = new Size(476, 44);
            _pnlSmsDemo.BackColor = AppTheme.StatusWarningBg;
            _pnlSmsDemo.BorderStyle = BorderStyle.FixedSingle;
            _pnlSmsDemo.Visible = false;

            _lblSmsDemo.Dock = DockStyle.Fill;
            _lblSmsDemo.Font = AppTheme.FontSmallBold;
            _lblSmsDemo.ForeColor = AppTheme.PrimaryActive;
            _lblSmsDemo.TextAlign = ContentAlignment.MiddleCenter;
            _pnlSmsDemo.Controls.Add(_lblSmsDemo);

            // Bước 2: Nhập OTP & Mật khẩu mới
            var grpBuoc2 = new GroupBox
            {
                Text = "Bước 2: Nhập mã OTP & mật khẩu mới",
                Font = AppTheme.FontBodyBold,
                ForeColor = AppTheme.PrimaryActive,
                BackColor = AppTheme.Surface,
                Location = new Point(24, 294),
                Size = new Size(476, 168)
            };

            var lblOtp = new Label { Text = "Mã OTP (6 số) (*):", Location = new Point(16, 30), AutoSize = true, Font = AppTheme.FontBody, ForeColor = AppTheme.TextPrimary };
            StyleInput(_txtMaOtp, new Point(165, 26), 160, 3);
            _txtMaOtp.MaxLength = 6;

            var lblMkMoi = new Label { Text = "Mật khẩu mới (*):", Location = new Point(16, 68), AutoSize = true, Font = AppTheme.FontBody, ForeColor = AppTheme.TextPrimary };
            StyleInput(_txtMatKhauMoi, new Point(165, 64), 290, 4);
            _txtMatKhauMoi.UseSystemPasswordChar = true;

            var lblXacNhan = new Label { Text = "Xác nhận MK (*):", Location = new Point(16, 106), AutoSize = true, Font = AppTheme.FontBody, ForeColor = AppTheme.TextPrimary };
            StyleInput(_txtXacNhanMatKhau, new Point(165, 102), 290, 5);
            _txtXacNhanMatKhau.UseSystemPasswordChar = true;

            _chkHienMatKhau.Text = "Hiện mật khẩu";
            AppTheme.ApplyCheckBox(_chkHienMatKhau);
            _chkHienMatKhau.Font = AppTheme.FontSmall;
            _chkHienMatKhau.ForeColor = AppTheme.TextSecondary;
            _chkHienMatKhau.Location = new Point(165, 136);
            _chkHienMatKhau.AutoSize = true;
            _chkHienMatKhau.TabIndex = 6;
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

            _lblThongBao.Location = new Point(24, 466);
            _lblThongBao.Size = new Size(476, 30);
            _lblThongBao.Font = AppTheme.FontSmallBold;
            _lblThongBao.ForeColor = AppTheme.StatusDangerText;
            _lblThongBao.TextAlign = ContentAlignment.MiddleCenter;

            _btnXacNhan.Text = "Đặt lại mật khẩu";
            _btnXacNhan.Size = new Size(180, 36);
            _btnXacNhan.Location = new Point(204, 502);
            _btnXacNhan.TabIndex = 7;
            AppTheme.ApplyPrimaryButton(_btnXacNhan);
            _btnXacNhan.Click += BtnXacNhan_Click;

            _btnDong.Text = "Đóng";
            _btnDong.Size = new Size(104, 36);
            _btnDong.Location = new Point(396, 502);
            _btnDong.TabIndex = 8;
            AppTheme.ApplySecondaryButton(_btnDong);
            _btnDong.Click += (s, e) => Close();

            Controls.AddRange(new Control[]
            {
                lblTitle, lblSub, grpBuoc1, _pnlSmsDemo, grpBuoc2, _lblThongBao, _btnXacNhan, _btnDong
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
            string sdt = _txtSdt.Text.Trim();

            if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(sdt))
            {
                _lblThongBao.ForeColor = AppTheme.StatusDangerText;
                _lblThongBao.Text = "Vui lòng nhập tên đăng nhập và số điện thoại đã đăng ký.";
                return;
            }

            _btnGuiOtp.Enabled = false;
            _btnGuiOtp.Text = "Đang gửi SMS...";

            try
            {
                using var scope = Program.ServiceProvider.CreateScope();
                var authService = scope.ServiceProvider.GetRequiredService<IAuthService>();

                var (success, message, demoOtp) = await authService.GuiOtpQuenMatKhauKhachHangAsync(username, sdt);
                if (!success)
                {
                    _lblThongBao.ForeColor = AppTheme.StatusDangerText;
                    _lblThongBao.Text = message;
                    _btnGuiOtp.Enabled = true;
                    _btnGuiOtp.Text = "Gửi mã OTP SMS";
                    return;
                }

                _lblThongBao.ForeColor = AppTheme.StatusSuccessText;
                _lblThongBao.Text = message;

                if (!string.IsNullOrWhiteSpace(demoOtp))
                {
                    _pnlSmsDemo.Visible = true;
                    _lblSmsDemo.Text = $"SMS mô phỏng tới {sdt}: Mã OTP là {demoOtp} (hiệu lực 5 phút)";
                }
                else
                {
                    _pnlSmsDemo.Visible = false;
                }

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
                _btnGuiOtp.Text = "Gửi mã OTP SMS";
            }
        }

        private async void BtnXacNhan_Click(object? sender, EventArgs e)
        {
            _lblThongBao.Text = string.Empty;

            string username = _txtTenDangNhap.Text.Trim();
            string sdt = _txtSdt.Text.Trim();
            string otp = _txtMaOtp.Text.Trim();
            string mkMoi = _txtMatKhauMoi.Text;
            string xacNhan = _txtXacNhanMatKhau.Text;

            if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(sdt))
            {
                _lblThongBao.ForeColor = AppTheme.StatusDangerText;
                _lblThongBao.Text = "Vui lòng nhập đầy đủ tên đăng nhập và số điện thoại.";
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

                var (success, message) = await authService.DatLaiMatKhauBangOtpAsync(username, sdt, otp, mkMoi);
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
