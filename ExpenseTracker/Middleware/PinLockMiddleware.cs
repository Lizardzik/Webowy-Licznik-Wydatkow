using ExpenseTracker.Data;
using ExpenseTracker.Models;
using ExpenseTracker.Services;
using Microsoft.Extensions.Caching.Memory;

namespace ExpenseTracker.Middleware
{
    public class PinLockMiddleware
    {
        private static readonly TimeSpan TokenCacheDuration = TimeSpan.FromMinutes(10);
        private readonly RequestDelegate _next;
        private readonly IMemoryCache _memoryCache;

        public PinLockMiddleware(RequestDelegate next, IMemoryCache memoryCache)
        {
            _next = next;
            _memoryCache = memoryCache;
        }

        public async Task InvokeAsync(HttpContext context, ApplicationDbContext dbContext, PinSecurityService pinSecurity)
        {
            PathString path = context.Request.Path;

            if (path.StartsWithSegments("/Auth"))
            {
                await _next(context);
                return;
            }

            string? cookieToken = context.Request.Cookies[PinSecurityService.AuthCookieName];
            if (!string.IsNullOrWhiteSpace(cookieToken) &&
                _memoryCache.TryGetValue(BuildCacheKey(cookieToken), out bool isValid) &&
                isValid)
            {
                await _next(context);
                return;
            }

            User user = await dbContext.GetOrCreateDefaultUserAsync();

            if (string.IsNullOrWhiteSpace(user.PinHash))
            {
                if (IsApiOrAjaxRequest(context, path))
                {
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    return;
                }

                context.Response.Redirect("/Auth/SetupPin");
                return;
            }

            string expectedToken = pinSecurity.GenerateSessionToken(user);

            if (!string.Equals(cookieToken, expectedToken, StringComparison.Ordinal))
            {
                if (IsApiOrAjaxRequest(context, path))
                {
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    return;
                }

                context.Response.Redirect("/Auth/Unlock");
                return;
            }

            _memoryCache.Set(BuildCacheKey(expectedToken), true, TokenCacheDuration);
            await _next(context);
        }

        private static string BuildCacheKey(string token) => $"PinAuthToken:{token}";

        private static bool IsApiOrAjaxRequest(HttpContext context, PathString path)
        {
            return path.StartsWithSegments("/Notification") ||
                   string.Equals(context.Request.Headers["X-Requested-With"], "XMLHttpRequest", StringComparison.OrdinalIgnoreCase);
        }
    }
}