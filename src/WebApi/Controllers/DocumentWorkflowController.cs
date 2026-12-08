using System;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Application.Common.Models;
using Application.Features.DocumentWorkflow;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace WebApi.Controllers
{
    [ApiController]
    [Authorize]
    [Route("api/documents/{documentId:guid}/workflow")]
    public class DocumentWorkflowController : ControllerBase
    {
        private readonly IDocumentWorkflowService _workflowService;

        public DocumentWorkflowController(IDocumentWorkflowService workflowService)
        {
            _workflowService = workflowService;
        }

        [HttpPost("submit")]
        public async Task<IActionResult> Submit(
            Guid documentId,
            [FromBody] SubmitDocumentRequest? request,
            CancellationToken cancellationToken)
        {
            var actorUserId = GetCurrentUserId();
            if (actorUserId is null)
            {
                return Unauthorized(ApiResponse.FailureResult("Không xác định được người dùng hiện tại."));
            }

            try
            {
                var result = await _workflowService.SubmitAsync(
                    documentId,
                    actorUserId.Value,
                    request?.Note,
                    cancellationToken);

                return Ok(ApiResponse<DocumentWorkflowResultDto>.SuccessResult(
                    result,
                    "Đã gửi tài liệu chờ phê duyệt."));
            }
            catch (Exception ex)
            {
                return MapWorkflowError(ex);
            }
        }

        [HttpPost("approve")]
        public async Task<IActionResult> Approve(
            Guid documentId,
            [FromBody] ApproveDocumentRequest? request,
            CancellationToken cancellationToken)
        {
            var actorUserId = GetCurrentUserId();
            if (actorUserId is null)
            {
                return Unauthorized(ApiResponse.FailureResult("Không xác định được người dùng hiện tại."));
            }

            try
            {
                var result = await _workflowService.ApproveAsync(
                    documentId,
                    actorUserId.Value,
                    request?.Note,
                    cancellationToken);

                return Ok(ApiResponse<DocumentWorkflowResultDto>.SuccessResult(
                    result,
                    "Đã phê duyệt tài liệu."));
            }
            catch (Exception ex)
            {
                return MapWorkflowError(ex);
            }
        }

        [HttpPost("reject")]
        public async Task<IActionResult> Reject(
            Guid documentId,
            [FromBody] RejectDocumentRequest? request,
            CancellationToken cancellationToken)
        {
            var actorUserId = GetCurrentUserId();
            if (actorUserId is null)
            {
                return Unauthorized(ApiResponse.FailureResult("Không xác định được người dùng hiện tại."));
            }

            if (request is null || string.IsNullOrWhiteSpace(request.Reason))
            {
                return BadRequest(ApiResponse.FailureResult("Lý do từ chối là bắt buộc."));
            }

            try
            {
                var result = await _workflowService.RejectAsync(
                    documentId,
                    actorUserId.Value,
                    request.Reason,
                    request.Note,
                    cancellationToken);

                return Ok(ApiResponse<DocumentWorkflowResultDto>.SuccessResult(
                    result,
                    "Đã từ chối tài liệu."));
            }
            catch (Exception ex)
            {
                return MapWorkflowError(ex);
            }
        }

        [HttpPost("archive")]
        public async Task<IActionResult> Archive(
            Guid documentId,
            [FromBody] ArchiveDocumentRequest? request,
            CancellationToken cancellationToken)
        {
            var actorUserId = GetCurrentUserId();
            if (actorUserId is null)
            {
                return Unauthorized(ApiResponse.FailureResult("Không xác định được người dùng hiện tại."));
            }

            try
            {
                var result = await _workflowService.ArchiveAsync(
                    documentId,
                    actorUserId.Value,
                    request?.Note,
                    cancellationToken);

                return Ok(ApiResponse<DocumentWorkflowResultDto>.SuccessResult(
                    result,
                    "Đã lưu trữ tài liệu."));
            }
            catch (Exception ex)
            {
                return MapWorkflowError(ex);
            }
        }

        private Guid? GetCurrentUserId()
        {
            var rawId = User.FindFirstValue(ClaimTypes.NameIdentifier)
                        ?? User.FindFirstValue("sub")
                        ?? User.FindFirstValue("userId");

            return Guid.TryParse(rawId, out var userId) ? userId : null;
        }

        private IActionResult MapWorkflowError(Exception ex) => ex switch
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