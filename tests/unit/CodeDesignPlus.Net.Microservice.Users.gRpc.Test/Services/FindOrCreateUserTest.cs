using CodeDesignPlus.Net.Exceptions;
using CodeDesignPlus.Net.Exceptions.Guards;
using CodeDesignPlus.Net.Microservice.Users.Application.User.Commands.FindOrCreateUser;
using FluentValidation;
using FluentValidation.Results;
using Errors = CodeDesignPlus.Net.Microservice.Users.Application.Errors;

namespace CodeDesignPlus.Net.Microservice.Users.gRpc.Test.Services;

/// <summary>
/// La respuesta de buscar o crear: la cuenta que quedó, o el rechazo con su código y su mensaje en cada idioma. Lo que se
/// puede reintentar sale como error de la llamada.
/// </summary>
public class FindOrCreateUserTest
{
    private static readonly Guid Tenant = Guid.Parse("6a3f1c2e-8b4d-4e7f-9a1c-2d3e4f5a6b7c");
    private static readonly Guid Requested = Guid.Parse("2a4c6e8f-0b1d-4f3a-8c5e-7a9b1c3d5e7f");
    private static readonly Guid Existing = Guid.Parse("7016cc93-cd49-4430-a3d4-0a02f92146f8");

    private readonly Mock<IMediator> mediator = new();

    private static ServerCallContext Context() => TestServerCallContext.Create(
        "FindOrCreateUser", null, DateTime.UtcNow.AddMinutes(1), [], CancellationToken.None, "127.0.0.1", null, null, _ => Task.CompletedTask, () => null, _ => { });

    private static FindOrCreateUserRequest Request(string? documentTypeId = "c0d0c000-0000-0000-0000-000000000031") => new()
    {
        Id = Requested.ToString(),
        FirstName = "Constructora Andina",
        LastName = "S.A.S.",
        DisplayName = "Constructora Andina S.A.S.",
        Email = "obras@andina.co",
        Phone = "+573001234567",
        DocumentNumber = "900123456-7",
        DocumentType = new gRpc.DocumentType { Id = documentTypeId ?? string.Empty, Value = "NIT", Code = "31" },
        Tenant = Tenant.ToString()
    };

    private void Throws(Exception exception) =>
        mediator.Setup(x => x.Send(It.IsAny<FindOrCreateUserCommand>(), It.IsAny<CancellationToken>())).ThrowsAsync(exception);

    [Fact]
    public async Task FindOrCreateUser_Reused_ReturnsTheAccountThatStayed()
    {
        // Arrange
        FindOrCreateUserCommand? sent = null;
        mediator.Setup(x => x.Send(It.IsAny<FindOrCreateUserCommand>(), It.IsAny<CancellationToken>()))
            .Callback<ICommand<FindOrCreateUserResult>, CancellationToken>((command, _) => sent = (FindOrCreateUserCommand)command)
            .ReturnsAsync(new FindOrCreateUserResult(Existing, "Andina", "Obras", "obras@andina.co", true));

        // Act
        var response = await new UserService(mediator.Object, RoleOptions.Create()).FindOrCreateUser(Request(), Context());

        // Assert
        Assert.Equal((Existing.ToString(), true, string.Empty, Requested, Tenant, "31"), (response.UserId, response.Reused, response.ErrorCode, sent!.Id, sent.Tenant, sent.DocumentType.Code));
    }

    [Fact]
    public async Task FindOrCreateUser_AccountDeactivatedByHand_RejectsIn206InTheFourLanguages()
    {
        // Arrange
        Throws(new CodeDesignPlusException(Layer.Application, Errors.UserEmailBelongsToDeactivatedAccount.With("obras@andina.co")));

        // Act
        var response = await new UserService(mediator.Object, RoleOptions.Create()).FindOrCreateUser(Request(), Context());

        // Assert
        Assert.Equal(("206", string.Empty), (response.ErrorCode, response.UserId));
        Assert.Equal(["en", "es", "fr", "pt"], response.ErrorMessages.Keys.Order());
        Assert.Contains("obras@andina.co", response.ErrorMessages["es"]);
    }

    [Fact]
    public async Task FindOrCreateUser_InvalidCommand_RejectsIn207()
    {
        // Arrange
        Throws(new ValidationException([new ValidationFailure("Phone", "must not be empty")]));

        // Act
        var response = await new UserService(mediator.Object, RoleOptions.Create()).FindOrCreateUser(Request(), Context());

        // Assert
        Assert.Equal("207", response.ErrorCode);
    }

    [Fact]
    public async Task FindOrCreateUser_DocumentTypeWithoutId_RejectsIn207WithoutSending()
    {
        // Act
        var response = await new UserService(mediator.Object, RoleOptions.Create()).FindOrCreateUser(Request(documentTypeId: null), Context());

        // Assert
        Assert.Equal(("207", 0), (response.ErrorCode, mediator.Invocations.Count));
    }

    [Fact]
    public async Task FindOrCreateUser_TenantUnknownToTheDirectory_FailsAsUnavailableSoTheCallerRetries()
    {
        // Arrange
        Throws(new CodeDesignPlusException(Layer.Application, Errors.TenantCouldNotBeResolved));

        // Act
        var exception = await Assert.ThrowsAsync<RpcException>(() => new UserService(mediator.Object, RoleOptions.Create()).FindOrCreateUser(Request(), Context()));

        // Assert
        Assert.Equal(StatusCode.Unavailable, exception.StatusCode);
    }

    [Fact]
    public async Task FindOrCreateUser_InfrastructureError_FailsTheCall()
    {
        // Arrange
        Throws(new CodeDesignPlusException(Layer.Infrastructure, "300", "Mongo is not answering"));

        // Act
        var exception = await Record.ExceptionAsync(() => new UserService(mediator.Object, RoleOptions.Create()).FindOrCreateUser(Request(), Context()));

        // Assert
        Assert.IsType<CodeDesignPlusException>(exception);
    }
}
