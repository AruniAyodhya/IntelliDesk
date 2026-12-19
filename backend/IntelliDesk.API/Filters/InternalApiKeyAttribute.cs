using System.Security.Cryptography;
using System.Text;
using IntelliDesk.Application.Settings;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Options;

namespace IntelliDesk.API.Filters;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class InternalApiKeyAttribute : Attribute, IAsyncActionFilter
{
    public const string HeaderName = "X-Internal-API-Key";

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var aiSettings = context.HttpContext.RequestServices
            .GetRequiredService<IOptions<AiServiceSettings>>().Value;

        var expected = aiSettings.InternalApiKey;
        if (string.IsNullOrWhiteSpace(expected) ||
            !context.HttpContext.Request.Headers.TryGetValue(HeaderName, out var providedValues))
        {
            context.Result = new UnauthorizedObjectResult(new { message = "Invalid or missing internal API key." });
            return;
        }

        var provided = providedValues.ToString();
        var expectedBytes = Encoding.UTF8.GetBytes(expected);
        var providedBytes = Encoding.UTF8.GetBytes(provided);

        if (expectedBytes.Length != providedBytes.Length ||
            !CryptographicOperations.FixedTimeEquals(expectedBytes, providedBytes))
        {
            context.Result = new UnauthorizedObjectResult(new { message = "Invalid or missing internal API key." });
            return;
        }

        await next();
    }
}
