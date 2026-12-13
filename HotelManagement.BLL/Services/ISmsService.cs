using System.Threading.Tasks;

namespace HotelManagement.BLL.Services
{
    public class SmsSendResult
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public bool IsDemoMode { get; set; }
        public string? DemoOtp { get; set; }
    }

    public interface ISmsService
    {
        Task<SmsSendResult> GuiMaOtpAsync(string soDienThoai, string maOtp);
    }
}
