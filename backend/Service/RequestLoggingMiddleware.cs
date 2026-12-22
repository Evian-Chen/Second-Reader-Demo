using System.Diagnostics;

namespace backend.Service
{
    /// <summary>
    /// 每個請求一個 request id（放進 log scope 與回應標頭），結束時記一行摘要。
    /// 只記方法、路徑、狀態碼與耗時：不記 query string（含搜尋字詞）、標頭（含 token）與 body。
    /// </summary>
    public class RequestLoggingMiddleware
    {
        public const string HeaderName = "X-Request-Id";

        private readonly RequestDelegate _next;
        private readonly ILogger<RequestLoggingMiddleware> _logger;

        public RequestLoggingMiddleware(RequestDelegate next, ILogger<RequestLoggingMiddleware> logger)
        {
            _next = next;
            _logger = logger;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            var requestId = context.TraceIdentifier;  // 由伺服器產生，不採用客戶端傳入的值
            context.Response.OnStarting(() =>
            {
                context.Response.Headers[HeaderName] = requestId;
                return Task.CompletedTask;
            });

            using var scope = _logger.BeginScope(new Dictionary<string, object> { ["RequestId"] = requestId });
            var started = Stopwatch.GetTimestamp();
            await _next(context);
            _logger.LogInformation("{Method} {Path} responded {StatusCode} in {ElapsedMs:0} ms",
                context.Request.Method, context.Request.Path.Value, context.Response.StatusCode,
                Stopwatch.GetElapsedTime(started).TotalMilliseconds);
        }
    }
}
