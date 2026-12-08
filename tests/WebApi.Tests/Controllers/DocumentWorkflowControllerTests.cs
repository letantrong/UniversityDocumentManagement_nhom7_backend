using System;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Application.Common.Models;
using Application.Features.DocumentWorkflow;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using WebApi.Controllers;
using Xunit;

namespace WebApi.Tests.Controllers;

public class DocumentWorkflowControllerTests
{
    private static DocumentWorkflowController CreateController(IDocumentWorkflowService service, Guid userId)
    {
        var controller = new DocumentWorkflowController(service)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(
                        [new Claim(ClaimTypes.NameIdentifier, userId.ToString())],
                        "TestAuth"))
                }
            }
        };

        return controller;
    }

    [Fact]
    public async Task Submit_Returns403Forbidden_WithFailureApiResponse_WhenUnauthorizedAccessThrown()
    {
        var documentId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var workflowService = new ThrowingWorkflowService(
            new UnauthorizedAccessException("Bạn không có quyền chỉnh sửa tài liệu."));
        var controller = CreateController(workflowService, userId);

        var actionResult = await controller.Submit(
            documentId,
            new SubmitDocumentRequest("Trình duyệt"),
            CancellationToken.None);

        var objectResult = Assert.IsType<ObjectResult>(actionResult);
        Assert.Equal(StatusCodes.Status403Forbidden, objectResult.StatusCode);

        var apiResponse = Assert.IsAssignableFrom<ApiResponse>(objectResult.Value);
        Assert.False(apiResponse.Success);
        Assert.Equal("Bạn không có quyền chỉnh sửa tài liệu.", apiResponse.Message);
    }

    private sealed class ThrowingWorkflowService(Exception exceptionToThrow) : IDocumentWorkflowService
    {
        public Task<DocumentWorkflowResultDto> SubmitAsync(
            Guid documentId,
            Guid actorUserId,
            string? note = null,
            CancellationToken cancellationToken = default) =>
            Task.FromException<DocumentWorkflowResultDto>(exceptionToThrow);

        public Task<DocumentWorkflowResultDto> ApproveAsync(
            Guid documentId,
            Guid actorUserId,
            string? note = null,
            CancellationToken cancellationToken = default) =>
            Task.FromException<DocumentWorkflowResultDto>(exceptionToThrow);

        public Task<DocumentWorkflowResultDto> RejectAsync(
            Guid documentId,
            Guid actorUserId,
            string reason,
            string? note = null,
            CancellationToken cancellationToken = default) =>
            Task.FromException<DocumentWorkflowResultDto>(exceptionToThrow);

        public Task<DocumentWorkflowResultDto> ArchiveAsync(
            Guid documentId,
            Guid actorUserId,
            string? note = null,
            CancellationToken cancellationToken = default) =>
            Task.FromException<DocumentWorkflowResultDto>(exceptionToThrow);
    }
}