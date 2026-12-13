using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Serilog;

namespace HotelManagement.BLL.Services
{
    public class SmsService : ISmsService
    {
        private static readonly HttpClient _httpClient = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(15)
        };

        private readonly IConfiguration? _configuration;

        public SmsService(IConfiguration? configuration = null)
        {
            _configuration = configuration;
        }

        public async Task<SmsSendResult> GuiMaOtpAsync(string soDienThoai, string maOtp)
        {
            if (string.IsNullOrWhiteSpace(soDienThoai) || string.IsNullOrWhiteSpace(maOtp))
            {
                return new SmsSendResult
                {
                    Success = false,
                    Message = "Số điện thoại hoặc mã OTP không hợp lệ."
                };
            }

            string sdtClean = soDienThoai.Trim();
            string? apiUrl = _configuration?["Sms:ApiUrl"]?.Trim();
            string? apiKey = _configuration?["Sms:ApiKey"]?.Trim();
            string sender = _configuration?["Sms:SenderName"]?.Trim() ?? "HotelManagement";

            string noiDung = $"[{sender}] Ma OTP dat lai mat khau cua ban la: {maOtp}. Co hieu luc trong 5 phut. Khong chia se ma nay.";

            // Nếu chưa cấu hình cổng SMS thật thì chạy chế độ SMS mô phỏng (Demo/Local)
            if (string.IsNullOrWhiteSpace(apiUrl))
            {
                Log.Information("[SmsService][DEMO SMS] Gửi tới {SoDienThoai} | Nội dung: {NoiDung}", sdtClean, noiDung);
                await Task.CompletedTask;
                return new SmsSendResult
                {
                    Success = true,
                    IsDemoMode = true,
                    DemoOtp = maOtp,
                    Message = $"Đã gửi tin nhắn SMS chứa mã OTP tới số {sdtClean}."
                };
            }

            try
            {
                var payload = new
                {
                    to = sdtClean,
                    sender,
                    message = noiDung,
                    otp = maOtp
                };

                using var request = new HttpRequestMessage(HttpMethod.Post, apiUrl);
                request.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
                if (!string.IsNullOrWhiteSpace(apiKey))
                {
                    request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
                }

                using var response = await _httpClient.SendAsync(request);
                if (response.IsSuccessStatusCode)
                {
                    Log.Information("[SmsService] Đã gửi SMS OTP tới {SoDienThoai} qua SMS Gateway.", sdtClean);
                    return new SmsSendResult
                    {
                        Success = true,
                        IsDemoMode = false,
                        Message = $"Đã gửi tin nhắn SMS chứa mã OTP tới số {sdtClean}."
                    };
                }

                string body = await response.Content.ReadAsStringAsync();
                Log.Warning("[SmsService] Gửi SMS thất bại tới {SoDienThoai}. Status: {Status}, Body: {Body}",
                    sdtClean, (int)response.StatusCode, body);
                return new SmsSendResult
                {
                    Success = false,
                    IsDemoMode = false,
                    Message = $"Không thể gửi tin nhắn SMS (mã lỗi {(int)response.StatusCode}). Vui lòng thử lại sau."
                };
            }
            catch (Exception ex)
            {
                Log.Error(ex, "[SmsService] Lỗi khi gửi SMS tới {SoDienThoai}", sdtClean);
                return new SmsSendResult
                {
                    Success = false,
                    IsDemoMode = false,
                    Message = $"Lỗi kết nối dịch vụ SMS: {ex.Message}"
                };
            }
        }
    }
}
