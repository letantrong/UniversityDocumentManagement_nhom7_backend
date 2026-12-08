using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Application.Common.Interfaces;
using Application.Common.Models;
using Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Application.Features.DocumentPermissions;

namespace WebApi.Controllers
{
    // Controller xử lý các endpoint phân quyền tài liệu
    [ApiController]
    [Authorize]
    [Route("api/documents/{documentId:guid}/permissions")]
    public class DocumentPermissionsController : ControllerBase
    {
        private readonly IDocumentPermissionService _permissionService;

        public DocumentPermissionsController(IDocumentPermissionService permissionService)
        {
            _permissionService = permissionService;
        }

        // Kiểm tra người dùng có quyền được yêu cầu trên tài liệu hay không
        [HttpGet("check")]
        public async Task<IActionResult> CheckPermission(
            Guid documentId,
            [FromQuery] DocumentPermissionType permissionType,
            [FromQuery] Guid? userId,
            CancellationToken cancellationToken)
        {
            // Ưu tiên userId truyền từ query; nếu không có thì lấy từ claim của người dùng hiện tại
            var targetUserId = userId ?? GetCurrentUserId();
            if (targetUserId is null)
            {
                return Unauthorized(ApiResponse.FailureResult("Không xác định được người dùng."));
            }

            try
            {
                var allowed = await _permissionService.HasPermissionAsync(
                    documentId,
                    targetUserId.Value,
                    permissionType,
                    cancellationToken);

                return Ok(ApiResponse<bool>.SuccessResult(
                    allowed,
                    allowed ? "Người dùng có quyền truy cập." : "Người dùng không có quyền truy cập."));
            }
            catch (Exception ex)
            {
                return MapError(ex);
            }
        }

        // Xác thực người dùng có quyền; trả về 403 Forbidden nếu thiếu quyền
        [HttpPost("ensure")]
        public async Task<IActionResult> EnsurePermission(
            Guid documentId,
            [FromQuery] DocumentPermissionType permissionType,
            [FromQuery] Guid? userId,
            CancellationToken cancellationToken)
        {
            var targetUserId = userId ?? GetCurrentUserId();
            if (targetUserId is null)
            {
                return Unauthorized(ApiResponse.FailureResult("Không xác định được người dùng."));
            }

            try
            {
                await _permissionService.EnsurePermissionAsync(
                    documentId,
                    targetUserId.Value,
                    permissionType,
                    cancellationToken);

                return Ok(ApiResponse.SuccessResult("Xác thực quyền thành công."));
            }
            catch (Exception ex)
            {
                return MapError(ex);
            }
        }

        // Đọc UserId từ các claim phổ biến trong token
        private Guid? GetCurrentUserId()
        {
            var rawId = User.FindFirstValue(ClaimTypes.NameIdentifier)
                        ?? User.FindFirstValue("sub")
                        ?? User.FindFirstValue("userId");

            return Guid.TryParse(rawId, out var id) ? id : null;
        }

        // Ánh xạ exception sang HTTP status code theo chuẩn ApiResponse
        private IActionResult MapError(Exception ex) => ex switch
        {
            KeyNotFoundException => NotFound(ApiResponse.FailureResult(ex.Message)),
            UnauthorizedAccessException => StatusCode(
                StatusCodes.Status403Forbidden,
                ApiResponse.FailureResult(ex.Message)),
            ArgumentException or InvalidOperationException => BadRequest(ApiResponse.FailureResult(ex.Message)),
            _ => throw ex
        };
    }
}