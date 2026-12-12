using ISynergy.Framework.AspNetCore.Extensions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace ISynergy.Framework.AspNetCore.Filters;

/// <summary>
/// Class RequestShouldBeLocalFilter. This class cannot be inherited.
/// Implements the <see cref="ActionFilterAttribute" />
/// </summary>
/// <seealso cref="ActionFilterAttribute" />
/// <remarks>
/// The check is <see cref="Extensions.HttpRequestExtensions.IsLocal"/>. A request relayed by a reverse proxy
/// (it carries a forwarding header) is refused, even when the proxy runs on the same host.
/// This is a diagnostic guard, not access control.
/// </remarks>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class)]
public sealed class RequestShouldBeLocalFilterAttribute : ActionFilterAttribute
{
    /// <summary>
    /// Called when [action executing].
    /// </summary>
    /// <param name="context">The context.</param>
    public override void OnActionExecuting(ActionExecutingContext context)
    {
        if (!context.HttpContext.Request.IsLocal())
            context.Result = new ForbidResult();
    }
}
