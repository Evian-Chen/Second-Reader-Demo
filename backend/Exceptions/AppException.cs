namespace backend.Exceptions
{
    /// <summary>
    /// 可預期的業務例外。由 <see cref="backend.Service.ApiExceptionMiddleware"/> 轉成對應的 HTTP 狀態碼與統一錯誤格式。
    /// </summary>
    public abstract class AppException : Exception
    {
        public abstract int StatusCode { get; }
        public string Code { get; }

        protected AppException(string code, string message) : base(message)
        {
            Code = code;
        }
    }

    /// <summary>400：請求內容不合法。</summary>
    public class BadRequestException(string code, string message) : AppException(code, message)
    {
        public override int StatusCode => StatusCodes.Status400BadRequest;
    }

    /// <summary>401：未登入或身分無效。</summary>
    public class UnauthorizedException(string message = "Unauthorized.") : AppException(ErrorCodes.Unauthorized, message)
    {
        public override int StatusCode => StatusCodes.Status401Unauthorized;
    }

    /// <summary>403：已登入但沒有權限操作該資源。</summary>
    public class ForbiddenException(string code = ErrorCodes.Forbidden, string message = "Forbidden.") : AppException(code, message)
    {
        public override int StatusCode => StatusCodes.Status403Forbidden;
    }

    /// <summary>404：找不到資源。</summary>
    public class NotFoundException(string code, string message) : AppException(code, message)
    {
        public override int StatusCode => StatusCodes.Status404NotFound;
    }

    /// <summary>409：與目前資源狀態衝突（狀態不允許、重複、並發失敗）。</summary>
    public class ConflictException(string code, string message) : AppException(code, message)
    {
        public override int StatusCode => StatusCodes.Status409Conflict;
    }
}

namespace backend.Exceptions
{
    /// <summary>502：外部服務（Google Books 等）失敗。</summary>
    public class ExternalServiceException(string message) : AppException(ErrorCodes.ExternalServiceError, message)
    {
        public override int StatusCode => StatusCodes.Status502BadGateway;
    }
}
