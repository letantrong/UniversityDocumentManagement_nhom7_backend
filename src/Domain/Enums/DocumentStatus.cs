namespace Domain.Enums
{
    public enum DocumentStatus
    {
        Draft = 0,      // Bản nháp
        Pending = 1,    // Chờ phê duyệt
        Approved = 2,   // Đã phê duyệt
        Rejected = 3,   // Bị từ chối
        Archived = 4    // Đã lưu trữ
    }
}