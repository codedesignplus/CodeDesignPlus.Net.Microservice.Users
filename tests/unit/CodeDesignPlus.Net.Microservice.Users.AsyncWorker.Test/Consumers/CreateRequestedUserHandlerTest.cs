using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CodeDesignPlus.Net.Core.Abstractions;
using CodeDesignPlus.Net.Exceptions;
using CodeDesignPlus.Net.Microservice.Users.Application.User.Commands.AddTenant;
using CodeDesignPlus.Net.Microservice.Users.Application.User.Commands.CreateUser;
using CodeDesignPlus.Net.Microservice.Users.AsyncWorker.Consumers;
using CodeDesignPlus.Net.Microservice.Users.AsyncWorker.DomainEvents;
using CodeDesignPlus.Net.Microservice.Users.Domain;
using CodeDesignPlus.Net.Microservice.Users.Domain.DomainEvents;
using CodeDesignPlus.Net.Microservice.Users.Domain.Repositories;
using CodeDesignPlus.Net.Microservice.Users.Domain.ValueObjects;
using CodeDesignPlus.Net.PubSub.Abstractions;
using CodeDesignPlus.Net.Security.Abstractions;
using FluentValidation;
using FluentValidation.Results;
using Mediator;
using Microsoft.Extensions.Logging.Abstractions;
using ApplicationErrors = CodeDesignPlus.Net.Microservice.Users.Application.Errors;

namespace CodeDesignPlus.Net.Microservice.Users.AsyncWorker.Test.Consumers;

/// <summary>
/// La persona que pide la puesta en marcha se da de alta por el mismo camino de la pantalla al invitar a alguien: un
/// correo con cuenta reutiliza esa cuenta, uno nuevo crea el usuario y lo asocia a la copropiedad, y siempre hay respuesta
/// (pendings/748).
/// </summary>
public class CreateRequestedUserHandlerTest
{
    private static readonly Guid Tenant = Guid.Parse("6a3f1c2e-8b4d-4e7f-9a1c-2d3e4f5a6b7c");
    private static readonly Guid ImportId = Guid.Parse("9e8d7c6b-5a4f-4e3d-8c2b-1a0f9e8d7c6b");
    private static readonly Guid Requested = Guid.Parse("2a4c6e8f-0b1d-4f3a-8c5e-7a9b1c3d5e7f");
    private static readonly Guid Existing = Guid.Parse("7016cc93-cd49-4430-a3d4-0a02f92146f8");
    private static readonly DocumentType Nit = new(Guid.Parse("c0d0c000-0000-0000-0000-000000000031"), "NIT", "31");

    private readonly Mock<ISender> sender = new();
    private readonly Mock<IUserRepository> repository = new();
    private readonly Mock<ITenantDirectory> tenants = new();
    private readonly Mock<IPubSub> pubSub = new();
    private readonly List<IDomainEvent> published = [];
    private readonly List<object> sent = [];

    public CreateRequestedUserHandlerTest()
    {
        tenants.Setup(x => x.GetSnapshotAsync(Tenant, It.IsAny<CancellationToken>())).ReturnsAsync(new CodeDesignPlus.Net.Security.Abstractions.Models.Tenant { Id = Tenant, Name = "Conjunto Las Acacias" });
        repository.Setup(x => x.FindAsync<UserAggregate>(Requested, It.IsAny<CancellationToken>())).ReturnsAsync(User(Requested, "obras@andina.co", true));

        sender.Setup(x => x.Send(It.IsAny<CreateUserCommand>(), It.IsAny<CancellationToken>())).Callback<ICommand<Unit>, CancellationToken>((c, _) => sent.Add(c)).ReturnsAsync(Unit.Value);
        sender.Setup(x => x.Send(It.IsAny<AddTenantCommand>(), It.IsAny<CancellationToken>())).Callback<ICommand<Unit>, CancellationToken>((c, _) => sent.Add(c)).ReturnsAsync(Unit.Value);

        pubSub.Setup(x => x.PublishAsync(It.IsAny<IDomainEvent>(), It.IsAny<CancellationToken>())).Callback<IDomainEvent, CancellationToken>((e, _) => published.Add(e)).Returns(Task.CompletedTask);
    }

    private static UserAggregate User(Guid id, string email, bool active) =>
        UserAggregate.Create(id, "Constructora Andina", "S.A.S.", email, "+573001234567", "Constructora Andina S.A.S.", "900123456-7", Nit, active, DocumentCheckDigitRules.None);

    private static UserCreationRequestedDomainEvent Request(string email = "obras@andina.co") =>
        new(ImportId, Requested, "Constructora Andina", "S.A.S.", "Constructora Andina S.A.S.", email, "+573001234567", "900123456-7", Nit, Guid.NewGuid(), Tenant);

    private CreateRequestedUserHandler Handler() => new(sender.Object, repository.Object, tenants.Object, pubSub.Object, NullLogger<CreateRequestedUserHandler>.Instance);

    [Fact]
    public async Task HandleAsync_NewEmail_CreatesTheUserThenJoinsItToTheTenantByItsName()
    {
        // Act
        await Handler().HandleAsync(Request(), CancellationToken.None);

        // Assert
        var create = Assert.IsType<CreateUserCommand>(sent[0]);
        var join = Assert.IsType<AddTenantCommand>(sent[1]);
        Assert.Equal(
            (Requested, "obras@andina.co", "+573001234567", "31", "900123456-7", true, Requested, Tenant, "Conjunto Las Acacias"),
            (create.Id, create.Email, create.Phone, create.DocumentType.Code, create.DocumentNumber, create.IsActive, join.UserId, join.Tenant.Id, join.Tenant.Name));
    }

    [Fact]
    public async Task HandleAsync_NewEmail_AnswersWithTheNewUser()
    {
        // Act
        await Handler().HandleAsync(Request(), CancellationToken.None);

        // Assert
        var answer = Assert.IsType<UserCreationRequestCompletedDomainEvent>(Assert.Single(published));
        Assert.Equal((Requested, ImportId, Requested, false, Tenant), (answer.AggregateId, answer.RequestId, answer.RequestedUserId, answer.Reused, answer.Tenant));
    }

    [Fact]
    public async Task HandleAsync_EmailWithAnAccount_ReusesItWithoutCreatingNorJoining()
    {
        // Arrange
        repository.Setup(x => x.FindByEmailAsync("OBRAS@andina.co", It.IsAny<CancellationToken>())).ReturnsAsync(User(Existing, "obras@andina.co", true));

        // Act
        await Handler().HandleAsync(Request("OBRAS@andina.co"), CancellationToken.None);

        // Assert
        var answer = Assert.IsType<UserCreationRequestCompletedDomainEvent>(Assert.Single(published));
        Assert.Equal((Existing, Requested, true, 0), (answer.AggregateId, answer.RequestedUserId, answer.Reused, sent.Count));
    }

    [Fact]
    public async Task HandleAsync_EmailOfAnAccountReleasedByTheSystem_ReusesIt()
    {
        // Arrange
        var released = User(Existing, "obras@andina.co", true);
        released.Release(Guid.NewGuid());
        repository.Setup(x => x.FindByEmailAsync("obras@andina.co", It.IsAny<CancellationToken>())).ReturnsAsync(released);

        // Act
        await Handler().HandleAsync(Request(), CancellationToken.None);

        // Assert
        Assert.Equal((Existing, true), (Assert.IsType<UserCreationRequestCompletedDomainEvent>(Assert.Single(published)).AggregateId, true));
    }

    [Fact]
    public async Task HandleAsync_EmailOfAnAccountDeactivatedByHand_RejectsInTheFourLanguages()
    {
        // Arrange
        repository.Setup(x => x.FindByEmailAsync("obras@andina.co", It.IsAny<CancellationToken>())).ReturnsAsync(User(Existing, "obras@andina.co", false));

        // Act
        await Handler().HandleAsync(Request(), CancellationToken.None);

        // Assert
        var rejection = Assert.IsType<UserCreationRequestRejectedDomainEvent>(Assert.Single(published));
        Assert.Equal((Requested, ImportId, ApplicationErrors.UserEmailBelongsToDeactivatedAccount.Code, 0), (rejection.AggregateId, rejection.RequestId, rejection.Code, sent.Count));
        Assert.Equal(["en", "es", "fr", "pt"], rejection.Messages.Keys.Order());
        Assert.Contains("obras@andina.co", rejection.Messages["es"]);
    }

    [Fact]
    public async Task HandleAsync_RetryAfterTheUserWasCreated_JoinsItAndAnswersAsNew()
    {
        // Arrange
        repository.Setup(x => x.FindByEmailAsync("obras@andina.co", It.IsAny<CancellationToken>())).ReturnsAsync(User(Requested, "obras@andina.co", true));

        // Act
        await Handler().HandleAsync(Request(), CancellationToken.None);

        // Assert
        var answer = Assert.IsType<UserCreationRequestCompletedDomainEvent>(Assert.Single(published));
        Assert.Equal((Requested, false, true), (answer.AggregateId, answer.Reused, sent.OfType<AddTenantCommand>().Any()));
    }

    [Fact]
    public async Task HandleAsync_BusinessRuleRejectsTheUser_AnswersWithTheReason()
    {
        // Arrange
        sender.Setup(x => x.Send(It.IsAny<CreateUserCommand>(), It.IsAny<CancellationToken>())).ThrowsAsync(new CodeDesignPlusException(Layer.Application, ApplicationErrors.UserEmailAlreadyExists));

        // Act
        await Handler().HandleAsync(Request(), CancellationToken.None);

        // Assert
        var rejection = Assert.IsType<UserCreationRequestRejectedDomainEvent>(Assert.Single(published));
        Assert.Equal((ApplicationErrors.UserEmailAlreadyExists.Code, false), (rejection.Code, sent.OfType<AddTenantCommand>().Any()));
    }

    [Fact]
    public async Task HandleAsync_InvalidRequest_AnswersInvalidRequest()
    {
        // Arrange
        sender.Setup(x => x.Send(It.IsAny<CreateUserCommand>(), It.IsAny<CancellationToken>())).ThrowsAsync(new ValidationException([new ValidationFailure("Phone", "must not be empty")]));

        // Act
        await Handler().HandleAsync(Request(), CancellationToken.None);

        // Assert
        Assert.Equal(ApplicationErrors.UserCreationRequestIsInvalid.Code, Assert.IsType<UserCreationRequestRejectedDomainEvent>(Assert.Single(published)).Code);
    }

    [Fact]
    public async Task HandleAsync_TenantCannotBeResolved_ThrowsSoTheBusRetries()
    {
        // Arrange
        tenants.Setup(x => x.GetSnapshotAsync(Tenant, It.IsAny<CancellationToken>())).ReturnsAsync((CodeDesignPlus.Net.Security.Abstractions.Models.Tenant?)null);

        // Act
        var exception = await Record.ExceptionAsync(() => Handler().HandleAsync(Request(), CancellationToken.None));

        // Assert
        Assert.Equal((true, 0), (exception is CodeDesignPlusException, published.Count));
    }

    /// <summary>
    /// El JSON que publica ms-organization, fijado en su <c>SerializationContractTest</c>.
    /// </summary>
    private const string RequestedJson = """{"UserId":"3c4d5e6f-7a8b-4c9d-8e0f-1a2b3c4d5e6f","FirstName":"Constructora Andina","LastName":"S.A.S.","DisplayName":"Constructora Andina S.A.S.","Email":"obras@andina.co","Phone":"+573001234567","DocumentNumber":"900123456-7","DocumentType":{"Id":"7e8f9a0b-1c2d-4e3f-9a4b-5c6d7e8f9a0b","Value":"NIT","Code":"31"},"RequestedBy":"3c4d5e6f-7a8b-4c9d-8e0f-1a2b3c4d5e6f","Tenant":"9b3e7c1a-2f4d-4e8b-a6c5-1d0f3e7a9b24","AggregateId":"6f1c2a9e-3b4d-4e5f-8a7b-9c0d1e2f3a4b","EventId":"1d2e3f4a-5b6c-4d7e-8f9a-0b1c2d3e4f5a","OccurredAt":"2026-12-05T14:30:15Z","Metadata":{}}""";

    [Fact]
    public void Deserialize_TheJsonOfMsOrganization_ReadsThePersonAndTheDocumentCode()
    {
        // Act
        var request = JsonSerializer.Deserialize<UserCreationRequestedDomainEvent>(RequestedJson);

        // Assert
        Assert.Equal(
            (Guid.Parse("3c4d5e6f-7a8b-4c9d-8e0f-1a2b3c4d5e6f"), "obras@andina.co", "+573001234567", "31", Guid.Parse("9b3e7c1a-2f4d-4e8b-a6c5-1d0f3e7a9b24")),
            (request.UserId, request.Email, request.Phone, request.DocumentType.Code, request.Tenant));
    }
}
