namespace Domain.Enums
{
    public enum NotificationType
    {
        DocumentUploaded = 0,   // Tài liệu mới được tải lên
        DocumentSubmitted = 1,  // Tài liệu được gửi chờ duyệt
        DocumentApproved = 2,   // Tài liệu đã được phê duyệt
        DocumentRejected = 3,   // Tài liệu bị từ chối
        QrSessionUpdated = 4    // Phiên tiếp nhận QR cập nhật trạng thái
    }
}