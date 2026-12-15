using System.Text.Json;
using backend.Dto.Error;
using backend.Exceptions;
using backend.Service;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace backend.Tests.Service;

public class ApiExceptionMiddlewareTests
{
    private static async Task<(int Status, ApiErrorResponse? Body, DefaultHttpContext Ctx)> RunAsync(
        Exception? toThrow, Action<DefaultHttpContext>? arrange = null)
    {
        var ctx = new DefaultHttpContext();
        ctx.Response.Body = new MemoryStream();
        arrange?.Invoke(ctx);

        var middleware = new ApiExceptionMiddleware(
            NullLogger<ApiExceptionMiddleware>.Instance,
            _ => toThrow == null ? Task.CompletedTask : throw toThrow);

        await middleware.InvokeAsync(ctx);

        ctx.Response.Body.Position = 0;
        ApiErrorResponse? body = null;
        if (ctx.Response.Body.Length > 0)
            body = await JsonSerializer.DeserializeAsync<ApiErrorResponse>(ctx.Response.Body,
                new JsonSerializerOptions(JsonSerializerDefaults.Web));
        return (ctx.Response.StatusCode, body, ctx);
    }

    public static TheoryData<AppException, int> AppExceptions => new()
    {
        { new NotFoundException(ErrorCodes.BookNotFound, "nf"), 404 },
        { new ConflictException(ErrorCodes.CartEmpty, "c"), 409 },
        { new ForbiddenException(ErrorCodes.BookNotOwner, "f"), 403 },
        { new BadRequestException(ErrorCodes.ValidationError, "b"), 400 },
        { new UnauthorizedException(), 401 },
        { new ExternalServiceException("g"), 502 },
    };

    [Theory]
    [MemberData(nameof(AppExceptions))]
    public async Task App_exceptions_map_to_their_status_code_and_stable_error_code(AppException ex, int status)
    {
        var (actual, body, _) = await RunAsync(ex);

        Assert.Equal(status, actual);
        Assert.NotNull(body);
        Assert.Equal(ex.Code, body!.Code);
        Assert.Equal(ex.Message, body.Error);
    }

    [Fact]
    public async Task Request_that_does_not_throw_is_left_untouched()
    {
        var (status, body, _) = await RunAsync(null);
        Assert.Equal(200, status);
        Assert.Null(body);
    }

    [Fact]
    public async Task Legacy_unauthorized_access_exception_becomes_401()
    {
        var (status, body, _) = await RunAsync(new UnauthorizedAccessException("no user"));
        Assert.Equal(401, status);
        Assert.Equal(ErrorCodes.Unauthorized, body!.Code);
    }

    [Fact]
    public async Task Concurrency_conflict_becomes_409()
    {
        var (status, body, _) = await RunAsync(new DbUpdateConcurrencyException("stale"));
        Assert.Equal(409, status);
        Assert.Equal(ErrorCodes.Conflict, body!.Code);
    }

    [Fact]
    public async Task Unexpected_exceptions_become_500_without_leaking_the_message()
    {
        var (status, body, _) = await RunAsync(new InvalidOperationException("secret connection string"));

        Assert.Equal(500, status);
        Assert.Equal(ErrorCodes.InternalError, body!.Code);
        Assert.DoesNotContain("secret", body.Error);
    }

    [Fact]
    public async Task Invalid_operation_is_no_longer_treated_as_a_conflict()
    {
        // Phase 2：InvalidOperationException 不再一律當 409
        var (status, _, _) = await RunAsync(new InvalidOperationException("x"));
        Assert.Equal(500, status);
    }

    [Fact]
    public async Task Aborted_requests_produce_no_response_body()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var (_, body, _) = await RunAsync(new OperationCanceledException(), c => c.RequestAborted = cts.Token);
        Assert.Null(body);
    }

    [Fact]
    public async Task Cancellation_that_is_not_a_client_abort_is_an_internal_error()
    {
        var (status, _, _) = await RunAsync(new OperationCanceledException());
        Assert.Equal(500, status);
    }

    [Fact]
    public async Task Partial_responses_are_not_overwritten()
    {
        var ctx = new DefaultHttpContext();
        ctx.Response.Body = new MemoryStream();
        var feature = new StartedResponseFeature();
        ctx.Features.Set<Microsoft.AspNetCore.Http.Features.IHttpResponseFeature>(feature);

        var middleware = new ApiExceptionMiddleware(NullLogger<ApiExceptionMiddleware>.Instance,
            _ => throw new ConflictException(ErrorCodes.Conflict, "late"));
        await middleware.InvokeAsync(ctx);

        Assert.Equal(200, ctx.Response.StatusCode);
        Assert.Equal(0, ctx.Response.Body.Length);
    }

    private sealed class StartedResponseFeature : Microsoft.AspNetCore.Http.Features.IHttpResponseFeature
    {
        public int StatusCode { get; set; } = 200;
        public string? ReasonPhrase { get; set; }
        public IHeaderDictionary Headers { get; set; } = new HeaderDictionary();
        public Stream Body { get; set; } = new MemoryStream();
        public bool HasStarted => true;
        public void OnStarting(Func<object, Task> callback, object state) { }
        public void OnCompleted(Func<object, Task> callback, object state) { }
    }
}
