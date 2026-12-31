using System.Diagnostics;
using CodeDesignPlus.Net.Core.Abstractions.Options;
using CodeDesignPlus.Net.Exceptions;
using CodeDesignPlus.Net.Microservice.Users.Application.Exceptions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Options;

namespace CodeDesignPlus.Net.Microservice.Users.Rest.Filters;

/// <summary>
/// Answers 403 to a <see cref="ForbiddenException"/>, with the same body as any other rejection.
/// </summary>
/// <remarks>
/// The exception middleware of the SDK answers 400 to every catalog error, and this is a lack of permission.
/// </remarks>
/// <param name="core">The name of the service and the address of its error documentation.</param>
/// <param name="logger">Logger for the rejected requests.</param>
public sealed class ForbiddenExceptionFilter(IOptions<CoreOptions> core, ILogger<ForbiddenExceptionFilter> logger) : IExceptionFilter
{
    private static readonly Newtonsoft.Json.JsonSerializerSettings SerializerSettings = JsonSerializer.CreateSettings(settings => settings.ContractResolver = new Newtonsoft.Json.Serialization.CamelCasePropertyNamesContractResolver());

    /// <inheritdoc/>
    public void OnException(ExceptionContext context)
    {
        if (context.Exception is not ForbiddenException { Error: { } error } exception)
        {
            return;
        }

        logger.LogWarning("The request {Method} {Path} was refused. Code: {Code}", context.HttpContext.Request.Method, context.HttpContext.Request.Path.Value, exception.Code);

        var message = error.GetMessage(ErrorLanguage.Current);

        var problem = new ProblemDetails
        {
            Type = $"{core.Value.ApiDocumentationBaseUrl}{core.Value.AppName}/application-{error.Code}",
            Title = message,
            Status = StatusCodes.Status403Forbidden,
            Detail = message,
            Instance = Activity.Current?.Id ?? context.HttpContext.TraceIdentifier
        };

        problem.Extensions["layer"] = exception.Layer.ToString();
        problem.Extensions["error_code"] = error.Code;

        context.Result = new ContentResult
        {
            StatusCode = StatusCodes.Status403Forbidden,
            ContentType = "application/problem+json",
            Content = JsonSerializer.Serialize(problem, SerializerSettings)
        };

        context.ExceptionHandled = true;
    }
}
