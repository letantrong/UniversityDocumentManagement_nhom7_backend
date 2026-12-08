namespace Domain.Enums
{
    public enum QrSessionStatus
    {
        Open = 0,       // Phiên tiếp nhận đang mở
        Scanned = 1,    // Đã được quét QR
        Confirmed = 2,  // Đã xác nhận tiếp nhận
        Expired = 3,    // Phiên đã hết hạn
        Closed = 4      // Phiên đã đóng
    }
}