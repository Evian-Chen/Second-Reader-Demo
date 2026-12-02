using backend.Dto.Error;
using backend.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace backend.Service
{
    /// <summary>
    /// 將例外統一轉成 <see cref="ApiErrorResponse"/>，方便與前端溝通。
    /// <see cref="AppException"/> 依其類型回對應狀態碼；其餘未預期例外記錄 log 並回 500。
    /// </summary>
    public class ApiExceptionMiddleware
    {
        private readonly ILogger<ApiExceptionMiddleware> _logger;
        private readonly RequestDelegate _next;

        public ApiExceptionMiddleware(ILogger<ApiExceptionMiddleware> logger, RequestDelegate next)
        {
            _logger = logger;
            _next = next;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            try
            {
                await _next(context);
            }
            catch (AppException ex)
            {
                await WriteError(context, ex.StatusCode, new ApiErrorResponse(ex.Message, ex.Code));
            }
            catch (UnauthorizedAccessException ex)
            {
                // 相容舊程式碼（HttpContext 取不到 AppUser 等情況）
                await WriteError(context, StatusCodes.Status401Unauthorized, new ApiErrorResponse(ex.Message, ErrorCodes.Unauthorized));
            }
            catch (DbUpdateConcurrencyException ex)
            {
                _logger.LogWarning(ex, "Concurrency conflict.");
                await WriteError(context, StatusCodes.Status409Conflict,
                    new ApiErrorResponse("The resource was modified by another request. Please retry.", ErrorCodes.Conflict));
            }
            catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
            {
                // 客戶端中斷連線，不需回應
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unhandled exception");
                if (ex is DbUpdateException { InnerException: not null } dbEx)
                    _logger.LogError(dbEx.InnerException, "DbUpdateException inner");

                // 不把內部錯誤訊息洩漏給客戶端
                await WriteError(context, StatusCodes.Status500InternalServerError,
                    new ApiErrorResponse("An unexpected error occurred.", ErrorCodes.InternalError));
            }
        }

        private async Task WriteError(HttpContext context, int statusCode, ApiErrorResponse payload)
        {
            if (context.Response.HasStarted)
            {
                _logger.LogWarning("Response already started; cannot write error body.");
                return;
            }
            context.Response.Clear();
            context.Response.StatusCode = statusCode;
            await context.Response.WriteAsJsonAsync(payload);
        }
    }
}
