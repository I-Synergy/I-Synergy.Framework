using ISynergy.Framework.Core.Extensions;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;


namespace ISynergy.Framework.AspNetCore.Filters;

/// <summary>
/// Checks if there are model parameters (ActionArguments) with a null value,
/// and tries to add a model error to the model state.
/// Only optional parameters with a default value of null are allowed.
/// </summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class)]
public sealed class NoNullModelsFilterAttribute : ActionFilterAttribute
{
    /// <summary>
    /// Called when [action executing].
    /// </summary>
    /// <param name="context">The context.</param>
    public override void OnActionExecuting(ActionExecutingContext context)
    {
        var optionalParameters = context.ActionDescriptor.Parameters
            .Where(p =>
            {
                var parameterInfo = (p as ControllerParameterDescriptor)?.ParameterInfo;
                if (parameterInfo is null) return false;
                return parameterInfo.IsOptional && parameterInfo.DefaultValue is null;
            })
            .Select(p => p.Name)
            .ToList();

        // Only required arguments are reported; an optional argument that is null is allowed.
        var names = context.ActionArguments
            .Where(arg => arg.Value is null && !optionalParameters.Contains(arg.Key))
            .Select(arg => arg.Key)
            .ToList();

        foreach (var name in names.EnsureNotNull())
        {
            context.ModelState.TryAddModelError(name, $"The {name} field is required.");
        }
    }
}
