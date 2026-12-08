namespace Domain.Enums
{
    public enum DocumentPermissionType
    {
        View = 0,       // Quyền xem tài liệu
        Download = 1,   // Quyền tải xuống tài liệu
        Edit = 2,       // Quyền chỉnh sửa tài liệu
        Delete = 3,     // Quyền xóa tài liệu
        Share = 4       // Quyền chia sẻ tài liệu
    }
}