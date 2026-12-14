using Domain.Entities;
using Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace WebApi.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/v1/folders")]
    public class FoldersController : ControllerBase
    {
        private readonly ApplicationDbContext _db; // Đổi tên class nếu DbContext của nhóm tên khác

        public FoldersController(ApplicationDbContext db)
        {
            _db = db;
        }

        // Lấy danh sách thư mục theo cấp (parentId = null lấy thư mục gốc)
        [HttpGet]
        public async Task<IActionResult> GetFolders([FromQuery] Guid? parentId, [FromQuery] Guid? departmentId, CancellationToken ct)
        {
            var query = _db.Folders.AsQueryable();

            if (parentId.HasValue)
                query = query.Where(f => f.ParentFolderId == parentId);
            else
                query = query.Where(f => f.ParentFolderId == null);

            if (departmentId.HasValue)
                query = query.Where(f => f.DepartmentId == departmentId);

            var folders = await query
                .OrderBy(f => f.Name)
                .Select(f => new
                {
                    f.Id,
                    f.Name,
                    f.ParentFolderId,
                    f.DepartmentId,
                    SubFolderCount = f.SubFolders.Count,
                    DocumentCount = f.Documents.Count(d => !d.IsDeleted)
                })
                .ToListAsync(ct);

            return Ok(new { success = true, data = folders });
        }

        // Tạo thư mục mới
        [HttpPost]
        public async Task<IActionResult> CreateFolder([FromBody] UpsertFolderRequest request, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(request.Name))
                return BadRequest(new { success = false, message = "Tên thư mục không được để trống." });

            var folder = new Folder
            {
                Name = request.Name.Trim(),
                ParentFolderId = request.ParentFolderId,
                DepartmentId = request.DepartmentId
            };

            _db.Folders.Add(folder);
            await _db.SaveChangesAsync(ct);

            return Ok(new { success = true, data = new { folder.Id, folder.Name, folder.ParentFolderId, folder.DepartmentId } });
        }

        // Đổi tên hoặc di chuyển thư mục
        [HttpPut("{id:guid}")]
        public async Task<IActionResult> UpdateFolder(Guid id, [FromBody] UpsertFolderRequest request, CancellationToken ct)
        {
            var folder = await _db.Folders.FindAsync(new object[] { id }, ct);
            if (folder == null) return NotFound(new { success = false, message = "Không tìm thấy thư mục." });

            if (request.ParentFolderId == id)
                return BadRequest(new { success = false, message = "Không thể chọn chính thư mục hiện tại làm thư mục cha." });

            folder.Name = request.Name.Trim();
            folder.ParentFolderId = request.ParentFolderId;
            folder.DepartmentId = request.DepartmentId;

            await _db.SaveChangesAsync(ct);
            return Ok(new { success = true, data = new { folder.Id, folder.Name, folder.ParentFolderId } });
        }

        // Xóa thư mục (chỉ cho xóa khi rỗng)
        [HttpDelete("{id:guid}")]
        public async Task<IActionResult> DeleteFolder(Guid id, CancellationToken ct)
        {
            var folder = await _db.Folders
                .Include(f => f.SubFolders)
                .Include(f => f.Documents)
                .FirstOrDefaultAsync(f => f.Id == id, ct);

            if (folder == null) return NotFound(new { success = false, message = "Không tìm thấy thư mục." });

            if (folder.SubFolders.Any() || folder.Documents.Any(d => !d.IsDeleted))
                return BadRequest(new { success = false, message = "Thư mục đang chứa dữ liệu, vui lòng xóa hoặc di chuyển dữ liệu bên trong trước." });

            _db.Folders.Remove(folder);
            await _db.SaveChangesAsync(ct);
            return Ok(new { success = true, message = "Đã xóa thư mục." });
        }
    }

    public record UpsertFolderRequest(string Name, Guid? ParentFolderId, Guid? DepartmentId);
}