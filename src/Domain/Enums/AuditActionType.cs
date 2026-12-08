namespace Domain.Enums
{
    public enum AuditActionType
    {
        Login = 0,              // Người dùng đăng nhập
        DocumentUpload = 1,     // Tải tài liệu lên
        DocumentEdit = 2,       // Chỉnh sửa tài liệu
        DocumentDelete = 3,     // Xóa tài liệu
        DocumentSubmit = 4,     // Gửi tài liệu chờ phê duyệt
        DocumentApprove = 5,    // Phê duyệt tài liệu
        DocumentReject = 6,     // Từ chối tài liệu
        DocumentArchive = 7,    // Lưu trữ tài liệu
        PermissionChange = 8    // Thay đổi phân quyền tài liệu
    }
}