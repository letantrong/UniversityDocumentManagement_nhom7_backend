using Domain.Entities;
using Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace WebApi.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/v1/document-categories")]
    public class DocumentCategoriesController : ControllerBase
    {
        private readonly ApplicationDbContext _db;

        public DocumentCategoriesController(ApplicationDbContext db)
        {
            _db = db;
        }

        [HttpGet]
        public async Task<IActionResult> GetAll(CancellationToken ct)
        {
            var items = await _db.DocumentCategories
                .OrderBy(c => c.Code)
                .Select(c => new { c.Id, c.Code, c.Name, c.Description })
                .ToListAsync(ct);

            return Ok(new { success = true, data = items });
        }

        [HttpPost]
        public async Task<IActionResult> Create([FromBody] UpsertCategoryRequest request, CancellationToken ct)
        {
            var code = request.Code.Trim().ToUpperInvariant();
            if (await _db.DocumentCategories.AnyAsync(c => c.Code == code, ct))
                return BadRequest(new { success = false, message = $"Mã danh mục '{code}' đã tồn tại." });

            var category = new DocumentCategory
            {
                Code = code,
                Name = request.Name.Trim(),
                Description = request.Description
            };

            _db.DocumentCategories.Add(category);
            await _db.SaveChangesAsync(ct);

            return Ok(new { success = true, data = new { category.Id, category.Code, category.Name, category.Description } });
        }

        [HttpPut("{id:guid}")]
        public async Task<IActionResult> Update(Guid id, [FromBody] UpsertCategoryRequest request, CancellationToken ct)
        {
            var category = await _db.DocumentCategories.FindAsync(new object[] { id }, ct);
            if (category == null) return NotFound(new { success = false, message = "Không tìm thấy danh mục." });

            category.Code = request.Code.Trim().ToUpperInvariant();
            category.Name = request.Name.Trim();
            category.Description = request.Description;

            await _db.SaveChangesAsync(ct);
            return Ok(new { success = true, data = new { category.Id, category.Code, category.Name } });
        }

        [HttpDelete("{id:guid}")]
        public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
        {
            var category = await _db.DocumentCategories.FindAsync(new object[] { id }, ct);
            if (category == null) return NotFound(new { success = false, message = "Không tìm thấy danh mục." });

            _db.DocumentCategories.Remove(category);
            await _db.SaveChangesAsync(ct);
            return Ok(new { success = true, message = "Đã xóa danh mục." });
        }
    }

    public record UpsertCategoryRequest(string Code, string Name, string? Description);
}