using backend.Dto.Book;
using System.Security.Claims;
using backend.Auth;
using backend.Interface;
using backend.Model;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Memory;

namespace backend.Tests.Service;

/// <summary>讀取請求共用短暫快取；寫入與 /api/me 一定讀資料庫，且寫入後快取失效。</summary>
public class UserProvisioningMiddlewareTests
{
    private sealed class CountingUsers : IAppUserService
    {
        public int Calls;
        public Task<AppUser> EnsureLocalUserAsync(string clerkUserId, string? email = null)
        {
            Calls++;
            return Task.FromResult(new AppUser { Id = Guid.NewGuid(), ClerkUserId = clerkUserId, AccountId = "acc_" + clerkUserId, Email = email ?? "" });
        }
        public Task<UploadUserBooksResultDto> CreateUserBookAsync(List<UploadUserBooksDto> uploadDtos, AppUser appUser) => throw new NotSupportedException();
    }

    private readonly CountingUsers _users = new();
    private readonly UserProvisioningMiddleware _middleware = new(_ => Task.CompletedTask, new MemoryCache(new MemoryCacheOptions()));

    private async Task<AppUser?> SendAsync(string method, string path, string? user = "u1")
    {
        var context = new DefaultHttpContext();
        context.Request.Method = method;
        context.Request.Path = path;
        if (user != null) context.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", user)], "test"));
        await _middleware.InvokeAsync(context, _users);
        return context.Items["AppUser"] as AppUser;
    }

    [Fact]
    public async Task Repeated_reads_hit_the_database_once_per_user()
    {
        await SendAsync("GET", "/api/me/cart");
        var second = await SendAsync("GET", "/api/me/orders");
        Assert.Equal(1, _users.Calls);
        Assert.Equal("acc_u1", second!.AccountId);

        var other = await SendAsync("GET", "/api/me/cart", "u2");
        Assert.Equal("acc_u2", other!.AccountId);  // 不同使用者不會互相拿到對方的資料
        Assert.Equal(2, _users.Calls);
    }

    [Fact]
    public async Task Writes_and_me_always_read_the_database_and_writes_invalidate_the_cache()
    {
        await SendAsync("GET", "/api/me/cart");
        await SendAsync("GET", "/api/me");
        await SendAsync("PUT", "/api/me");
        Assert.Equal(3, _users.Calls);
        await SendAsync("GET", "/api/me/cart");
        Assert.Equal(4, _users.Calls);
    }

    [Fact]
    public async Task Anonymous_requests_do_not_touch_the_database()
    {
        Assert.Null(await SendAsync("GET", "/api/books", null));
        Assert.Equal(0, _users.Calls);
    }
}
