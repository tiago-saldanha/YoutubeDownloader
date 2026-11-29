using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace YoutubeDownloader.Web.Middlewares
{
    public sealed class AnonymousSessionMiddleware(RequestDelegate next)
    {
        public async Task InvokeAsync(HttpContext context)
        {
            if ((HttpMethods.IsGet(context.Request.Method) && context.Request.Path == "/") ||
                (HttpMethods.IsPost(context.Request.Method) && context.Request.Path == "/api/session" && context.Request.HasJsonContentType()))
            {
                context.Response.Headers.CacheControl = "private, no-store";
                if (context.User.Identity?.IsAuthenticated != true)
                {
                    var identity = new ClaimsIdentity(
                        [new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString())],
                        CookieAuthenticationDefaults.AuthenticationScheme);
                    var principal = new ClaimsPrincipal(identity);
                    await context.SignInAsync(principal, new AuthenticationProperties { IsPersistent = true });
                    context.User = principal;
                }
            }

            await next(context);
        }
    }
}
