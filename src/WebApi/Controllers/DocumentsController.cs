using Application.Interfaces;
using Domain.Entities;
using Domain.Enums;
using Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace WebApi.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/v1/documents")]
    public class DocumentsController : ControllerBase
    {
        private readonly ApplicationDbContext _db;
        private readonly IFileStorageService _fileStorage;

        public DocumentsController(ApplicationDbContext db, IFileStorageService fileStorage)
        {
            _db = db;
            _fileStorage = fileStorage;
        }

        // 1. Lấy danh sách tài liệu (lọc theo thư mục, danh mục, tag, từ khóa)
        [HttpGet]
        public async Task<IActionResult> GetAll(
            [FromQuery] Guid? folderId,
            [FromQuery] Guid? categoryId,
            [FromQuery] string? tag,
            [FromQuery] string? keyword,
            CancellationToken ct)
        {
            var query = _db.Documents
                .Where(d => !d.IsDeleted)
                .Include(d => d.Category)
                .Include(d => d.Folder)
                .Include(d => d.DocumentTags).ThenInclude(dt => dt.Tag)
                .AsQueryable();

            if (folderId.HasValue) query = query.Where(d => d.FolderId == folderId);
            if (categoryId.HasValue) query = query.Where(d => d.CategoryId == categoryId);
            if (!string.IsNullOrWhiteSpace(tag))
                query = query.Where(d => d.DocumentTags.Any(dt => dt.Tag.Name == tag.Trim()));
            if (!string.IsNullOrWhiteSpace(keyword))
                query = query.Where(d => d.Title.Contains(keyword) || (d.DocumentNumber != null && d.DocumentNumber.Contains(keyword)));

            var items = await query.OrderByDescending(d => d.CreatedAt)
                .Select(d => new
                {
                    d.Id,
                    d.Title,
                    d.DocumentNumber,
                    Status = d.Status.ToString(),
                    d.CurrentVersionNumber,
                    Category = d.Category != null ? new { d.Category.Id, d.Category.Code, d.Category.Name } : null,
                    Folder = d.Folder != null ? new { d.Folder.Id, d.Folder.Name } : null,
                    Tags = d.DocumentTags.Select(t => new { t.Tag.Id, t.Tag.Name }),
                    d.CreatedAt
                })
                .ToListAsync(ct);

            return Ok(new { success = true, data = items });
        }

        // 2. Xem chi tiết 1 tài liệu kèm lịch sử phiên bản
        [HttpGet("{id:guid}")]
        public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
        {
            var doc = await _db.Documents
                .Where(d => d.Id == id && !d.IsDeleted)
                .Include(d => d.Category)
                .Include(d => d.Folder)
                .Include(d => d.DocumentTags).ThenInclude(dt => dt.Tag)
                .Include(d => d.Versions)
                .FirstOrDefaultAsync(ct);

            if (doc == null) return NotFound(new { success = false, message = "Không tìm thấy tài liệu." });

            return Ok(new
            {
                success = true,
                data = new
                {
                    doc.Id,
                    doc.Title,
                    doc.DocumentNumber,
                    doc.Description,
                    Status = doc.Status.ToString(),
                    doc.CurrentVersionNumber,
                    doc.FolderId,
                    doc.CategoryId,
                    Tags = doc.DocumentTags.Select(t => t.Tag.Name),
                    Versions = doc.Versions.OrderByDescending(v => v.VersionNumber).Select(v => new
                    {
                        v.Id,
                        v.VersionNumber,
                        v.FileName,
                        v.FileSizeBytes,
                        v.Sha256Checksum,
                        v.ChangeNote,
                        v.CreatedAt
                    })
                }
            });
        }

        // 3. Tạo mới tài liệu kèm file gốc (Version 1) và danh sách Tag
        [HttpPost]
        public async Task<IActionResult> Create([FromForm] CreateDocumentForm form, CancellationToken ct)
        {
            if (form.File == null || form.File.Length == 0)
                return BadRequest(new { success = false, message = "Tệp đính kèm là bắt buộc." });

            await using var stream = form.File.OpenReadStream();
            var stored = await _fileStorage.SaveFileAsync(stream, form.File.FileName, form.File.ContentType, "documents", ct);

            var doc = new Document
            {
                Title = form.Title.Trim(),
                DocumentNumber = form.DocumentNumber,
                Description = form.Description,
                FolderId = form.FolderId,
                CategoryId = form.CategoryId,
                DepartmentId = form.DepartmentId,
                Status = DocumentStatus.Draft,
                CurrentVersionNumber = 1
            };

            doc.Versions.Add(new DocumentVersion
            {
                DocumentId = doc.Id,
                VersionNumber = 1,
                FileName = form.File.FileName,
                RelativePath = stored.RelativePath,
                ContentType = stored.ContentType,
                FileSizeBytes = stored.FileSizeBytes,
                Sha256Checksum = stored.Sha256Checksum,
                ChangeNote = "Tải lên lần đầu"
            });

            if (form.Tags != null && form.Tags.Any())
            {
                await SyncDocumentTagsAsync(doc, form.Tags, ct);
            }

            _db.Documents.Add(doc);
            await _db.SaveChangesAsync(ct);

            return Ok(new { success = true, data = new { doc.Id, doc.Title, doc.CurrentVersionNumber } });
        }

        // 4. Cập nhật thông tin metadata & Tag của tài liệu
        [HttpPut("{id:guid}")]
        public async Task<IActionResult> UpdateMetadata(Guid id, [FromBody] UpdateDocumentMetadataRequest request, CancellationToken ct)
        {
            var doc = await _db.Documents
                .Include(d => d.DocumentTags)
                .FirstOrDefaultAsync(d => d.Id == id && !d.IsDeleted, ct);

            if (doc == null) return NotFound(new { success = false, message = "Không tìm thấy tài liệu." });

            doc.Title = request.Title.Trim();
            doc.DocumentNumber = request.DocumentNumber;
            doc.Description = request.Description;
            doc.FolderId = request.FolderId;
            doc.CategoryId = request.CategoryId;
            if (request.Status.HasValue) doc.Status = request.Status.Value;

            if (request.Tags != null)
            {
                doc.DocumentTags.Clear();
                await SyncDocumentTagsAsync(doc, request.Tags, ct);
            }

            await _db.SaveChangesAsync(ct);
            return Ok(new { success = true, message = "Cập nhật thông tin tài liệu thành công." });
        }

        // 5. Tải lên phiên bản mới của tài liệu (Version N + 1)
        [HttpPost("{id:guid}/versions")]
        public async Task<IActionResult> UploadNewVersion(Guid id, IFormFile file, [FromForm] string? changeNote, CancellationToken ct)
        {
            var doc = await _db.Documents.FirstOrDefaultAsync(d => d.Id == id && !d.IsDeleted, ct);
            if (doc == null) return NotFound(new { success = false, message = "Không tìm thấy tài liệu." });

            await using var stream = file.OpenReadStream();
            var stored = await _fileStorage.SaveFileAsync(stream, file.FileName, file.ContentType, "documents", ct);

            var nextVersion = doc.CurrentVersionNumber + 1;
            doc.CurrentVersionNumber = nextVersion;

            var version = new DocumentVersion
            {
                DocumentId = doc.Id,
                VersionNumber = nextVersion,
                FileName = file.FileName,
                RelativePath = stored.RelativePath,
                ContentType = stored.ContentType,
                FileSizeBytes = stored.FileSizeBytes,
                Sha256Checksum = stored.Sha256Checksum,
                ChangeNote = changeNote ?? $"Cập nhật phiên bản {nextVersion}"
            };

            _db.DocumentVersions.Add(version);
            await _db.SaveChangesAsync(ct);

            return Ok(new { success = true, data = new { doc.Id, version.VersionNumber, version.Sha256Checksum } });
        }

        // 6. Xem lịch sử tất cả phiên bản
        [HttpGet("{id:guid}/versions")]
        public async Task<IActionResult> GetVersions(Guid id, CancellationToken ct)
        {
            var versions = await _db.DocumentVersions
                .Where(v => v.DocumentId == id)
                .OrderByDescending(v => v.VersionNumber)
                .Select(v => new
                {
                    v.Id,
                    v.VersionNumber,
                    v.FileName,
                    v.FileSizeBytes,
                    v.Sha256Checksum,
                    v.ChangeNote,
                    v.CreatedAt
                })
                .ToListAsync(ct);

            return Ok(new { success = true, data = versions });
        }

        // 7. Tải tệp của một phiên bản cụ thể về máy
        [HttpGet("{id:guid}/versions/{versionNumber:int}/download")]
        public async Task<IActionResult> DownloadVersion(Guid id, int versionNumber, CancellationToken ct)
        {
            var version = await _db.DocumentVersions
                .FirstOrDefaultAsync(v => v.DocumentId == id && v.VersionNumber == versionNumber, ct);

            if (version == null) return NotFound(new { success = false, message = "Không tìm thấy phiên bản tài liệu." });

            var stream = await _fileStorage.GetFileStreamAsync(version.RelativePath, ct);
            return File(stream, version.ContentType, version.FileName);
        }

        // 8. Xóa mềm tài liệu
        [HttpDelete("{id:guid}")]
        public async Task<IActionResult> SoftDelete(Guid id, CancellationToken ct)
        {
            var doc = await _db.Documents.FirstOrDefaultAsync(d => d.Id == id && !d.IsDeleted, ct);
            if (doc == null) return NotFound(new { success = false, message = "Không tìm thấy tài liệu." });

            doc.IsDeleted = true;
            await _db.SaveChangesAsync(ct);
            return Ok(new { success = true, message = "Đã chuyển tài liệu vào thùng rác." });
        }

        // Hàm hỗ trợ tự động tìm hoặc tạo Tag mới khi gắn vào Document
        private async Task SyncDocumentTagsAsync(Document doc, IEnumerable<string> tagNames, CancellationToken ct)
        {
            var distinctNames = tagNames
                .Where(t => !string.IsNullOrWhiteSpace(t))
                .Select(t => t.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            var existingTags = await _db.Tags
                .Where(t => distinctNames.Contains(t.Name))
                .ToListAsync(ct);

            foreach (var name in distinctNames)
            {
                var tag = existingTags.FirstOrDefault(t => t.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
                if (tag == null)
                {
                    tag = new Tag { Name = name };
                    _db.Tags.Add(tag);
                }
                doc.DocumentTags.Add(new DocumentTag { Document = doc, Tag = tag });
            }
        }
    }

    public class CreateDocumentForm
    {
        public string Title { get; set; } = string.Empty;
        public string? DocumentNumber { get; set; }
        public string? Description { get; set; }
        public Guid? FolderId { get; set; }
        public Guid? CategoryId { get; set; }
        public Guid? DepartmentId { get; set; }
        public List<string>? Tags { get; set; }
        public IFormFile File { get; set; } = null!;
    }

    public record UpdateDocumentMetadataRequest(
        string Title,
        string? DocumentNumber,
        string? Description,
        Guid? FolderId,
        Guid? CategoryId,
        DocumentStatus? Status,
        List<string>? Tags);
}