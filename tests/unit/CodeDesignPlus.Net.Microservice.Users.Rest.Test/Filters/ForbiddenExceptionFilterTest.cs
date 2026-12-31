using CodeDesignPlus.Net.Core.Abstractions.Options;
using CodeDesignPlus.Net.Exceptions;
using CodeDesignPlus.Net.Microservice.Users.Application.Exceptions;
using CodeDesignPlus.Net.Microservice.Users.Rest.Filters;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging.Abstractions;

namespace CodeDesignPlus.Net.Microservice.Users.Rest.Test.Filters;

public class ForbiddenExceptionFilterTest
{
    private static readonly Error Reason = Application.Errors.PlatformAdministratorRoleIsRestricted;

    private readonly ForbiddenExceptionFilter filter = new(Microsoft.Extensions.Options.Options.Create(new CoreOptions { AppName = "ms-users", Business = "Tests", Version = "v1", Description = "Tests", Contact = new Contact { Name = "Tests", Email = "tests@fake.com" } }), NullLogger<ForbiddenExceptionFilter>.Instance);

    [Fact]
    public void OnException_Forbidden_Answers403WithTheCodeAndTheReason()
    {
        // Arrange
        var context = Context(new ForbiddenException(Reason));

        // Act
        this.filter.OnException(context);

        // Assert
        var result = Assert.IsType<ContentResult>(context.Result);

        Assert.True(context.ExceptionHandled);
        Assert.Equal(403, result.StatusCode);
        Assert.Equal("application/problem+json", result.ContentType);
        Assert.Contains($"\"error_code\":\"{Reason.Code}\"", result.Content);
        Assert.Contains(Reason.GetMessage(ErrorLanguage.Current), result.Content);
    }

    [Fact]
    public void OnException_AnyOtherRejection_IsLeftToTheMiddleware()
    {
        // Arrange
        var context = Context(new CodeDesignPlusException(Layer.Application, Application.Errors.UserNotFound));

        // Act
        this.filter.OnException(context);

        // Assert
        Assert.False(context.ExceptionHandled);
        Assert.Null(context.Result);
    }

    private static ExceptionContext Context(Exception exception)
    {
        return new ExceptionContext(new ActionContext(new DefaultHttpContext(), new RouteData(), new ActionDescriptor()), []) { Exception = exception };
    }
}
