using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Security.Claims;
using backend.Interface;
using backend.Model;
using Microsoft.Extensions.Caching.Memory;

namespace backend.Auth
{
    public class UserProvisioningMiddleware
    {
        private static readonly TimeSpan CacheDuration = TimeSpan.FromSeconds(60);

        private readonly RequestDelegate _next;
        private readonly IMemoryCache _cache;

        public UserProvisioningMiddleware(RequestDelegate next, IMemoryCache cache)
        {
            _next = next;
            _cache = cache;
        }

        public async Task InvokeAsync(HttpContext context, IAppUserService userService)
        {
            if (context.User?.Identity?.IsAuthenticated != true)
            {
                await _next(context);
                return;
            }

            var clerkUserId = context.User.FindFirstValue("sub");
            if (string.IsNullOrWhiteSpace(clerkUserId))
                throw new Exceptions.UnauthorizedException("Missing sub claim.");

            // 讀取類請求只需要使用者的 Id 與 AccountId，短暫快取可以省掉每個請求一趟資料庫往返。
            // /api/me 要回傳最新資料、寫入類請求需要被 EF 追蹤的實體，所以都不走快取。
            var cacheKey = $"app-user:{clerkUserId}";
            var isRead = HttpMethods.IsGet(context.Request.Method) && !context.Request.Path.Equals("/api/me", StringComparison.OrdinalIgnoreCase);
            if (isRead && _cache.TryGetValue(cacheKey, out AppUser? cached))
            {
                context.Items["AppUser"] = cached;
                await _next(context);
                return;
            }

            // email 來自 Clerk session token 的自訂 claim（Clerk Dashboard → Sessions → Customize session token）
            var email = context.User.FindFirstValue("email");
            var appUser = await userService.EnsureLocalUserAsync(clerkUserId, email);

            // 給 controller 拿
            context.Items["AppUser"] = appUser;

            if (isRead)
            {
                _cache.Set(cacheKey, new AppUser
                {
                    Id = appUser.Id,
                    ClerkUserId = appUser.ClerkUserId,
                    AccountId = appUser.AccountId,
                    Email = appUser.Email,
                }, CacheDuration);
                await _next(context);
                return;
            }

            try
            {
                await _next(context);
            }
            finally
            {
                _cache.Remove(cacheKey);  // 寫入可能改了 AccountId
            }
        }
    }

}