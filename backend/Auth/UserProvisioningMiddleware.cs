using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Security.Claims;
using backend.Interface;

namespace backend.Auth
{
    public class UserProvisioningMiddleware
    {
        private readonly RequestDelegate _next;

        public UserProvisioningMiddleware(RequestDelegate next)
        {
            _next = next;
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

            // email 來自 Clerk session token 的自訂 claim（Clerk Dashboard → Sessions → Customize session token）
            var email = context.User.FindFirstValue("email");
            var appUser = await userService.EnsureLocalUserAsync(clerkUserId, email);

            // 給 controller 拿
            context.Items["AppUser"] = appUser;

            await _next(context);
        }
    }

}