using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CodeDesignPlus.Net.Microservice.Users.Application.User.Commands.AddTenant;
using CodeDesignPlus.Net.Microservice.Users.Application.User.Commands.CreateUser;
using CodeDesignPlus.Net.Microservice.Users.Application.User.Commands.FindOrCreateUser;
using CodeDesignPlus.Net.Microservice.Users.Domain;
using CodeDesignPlus.Net.Microservice.Users.Domain.Repositories;
using CodeDesignPlus.Net.Microservice.Users.Domain.ValueObjects;
using Mediator;
using Xunit;
using Errors = CodeDesignPlus.Net.Microservice.Users.Application.Errors;

namespace CodeDesignPlus.Net.Microservice.Users.Application.Test.User.Commands.FindOrCreateUser;

/// <summary>
/// Buscar o crear sigue el camino de la pantalla al invitar a alguien: un correo con cuenta reutiliza esa cuenta, salvo la
/// desactivada a mano; uno nuevo crea el usuario y lo asocia al tenant con el nombre del directorio.
/// </summary>
public class FindOrCreateUserCommandHandlerTest
{
    private static readonly Guid Tenant = Guid.Parse("6a3f1c2e-8b4d-4e7f-9a1c-2d3e4f5a6b7c");
    private static readonly Guid Requested = Guid.Parse("2a4c6e8f-0b1d-4f3a-8c5e-7a9b1c3d5e7f");
    private static readonly Guid Existing = Guid.Parse("7016cc93-cd49-4430-a3d4-0a02f92146f8");
    private static readonly DocumentType Nit = new(Guid.Parse("c0d0c000-0000-0000-0000-000000000031"), "NIT", "31");

    private readonly Mock<ISender> sender = new();
    private readonly Mock<IUserRepository> repository = new();
    private readonly Mock<ITenantDirectory> tenants = new();
    private readonly List<object> sent = [];

    public FindOrCreateUserCommandHandlerTest()
    {
        tenants.Setup(x => x.GetSnapshotAsync(Tenant, It.IsAny<CancellationToken>())).ReturnsAsync(new CodeDesignPlus.Net.Security.Abstractions.Models.Tenant { Id = Tenant, Name = "Conjunto Las Acacias" });
        repository.Setup(x => x.FindAsync<UserAggregate>(Requested, It.IsAny<CancellationToken>())).ReturnsAsync(User(Requested, true));

        sender.Setup(x => x.Send(It.IsAny<ICommand<Unit>>(), It.IsAny<CancellationToken>())).Callback<ICommand<Unit>, CancellationToken>((c, _) => sent.Add(c)).ReturnsAsync(Unit.Value);
    }

    private static UserAggregate User(Guid id, bool active) =>
        UserAggregate.Create(id, "Constructora Andina", "S.A.S.", "obras@andina.co", "+573001234567", "Constructora Andina S.A.S.", "900123456-7", Nit, active, DocumentCheckDigitRules.None);

    private static FindOrCreateUserCommand Command(string email = "obras@andina.co") =>
        new(Requested, "Constructora Andina", "S.A.S.", "Constructora Andina S.A.S.", email, "+573001234567", "900123456-7", Nit, Tenant);

    private FindOrCreateUserCommandHandler Handler() => new(sender.Object, repository.Object, tenants.Object);

    [Fact]
    public async Task Handle_NewEmail_CreatesTheUserThenJoinsItToTheTenantByItsName()
    {
        // Act
        await Handler().Handle(Command(), CancellationToken.None);

        // Assert
        var create = Assert.IsType<CreateUserCommand>(sent[0]);
        var join = Assert.IsType<AddTenantCommand>(sent[1]);
        Assert.Equal(
            (Requested, "obras@andina.co", "+573001234567", "31", true, Requested, Tenant, "Conjunto Las Acacias"),
            (create.Id, create.Email, create.Phone, create.DocumentType.Code, create.IsActive, join.UserId, join.Tenant.Id, join.Tenant.Name));
    }

    [Fact]
    public async Task Handle_NewEmail_ReturnsTheNewUserAsNotReused()
    {
        // Act
        var result = await Handler().Handle(Command(), CancellationToken.None);

        // Assert
        Assert.Equal((Requested, false), (result.UserId, result.Reused));
    }

    [Fact]
    public async Task Handle_EmailWithAnAccount_ReusesItWithoutCreatingNorJoining()
    {
        // Arrange
        repository.Setup(x => x.FindByEmailAsync("OBRAS@andina.co", It.IsAny<CancellationToken>())).ReturnsAsync(User(Existing, true));

        // Act
        var result = await Handler().Handle(Command("OBRAS@andina.co"), CancellationToken.None);

        // Assert
        Assert.Equal((Existing, true, 0), (result.UserId, result.Reused, sent.Count));
    }

    [Fact]
    public async Task Handle_EmailOfAnAccountReleasedByTheSystem_ReusesIt()
    {
        // Arrange
        var released = User(Existing, true);
        released.Release(Guid.NewGuid());
        repository.Setup(x => x.FindByEmailAsync("obras@andina.co", It.IsAny<CancellationToken>())).ReturnsAsync(released);

        // Act
        var result = await Handler().Handle(Command(), CancellationToken.None);

        // Assert
        Assert.Equal((Existing, true), (result.UserId, result.Reused));
    }

    [Fact]
    public async Task Handle_EmailOfAnAccountDeactivatedByHand_RefusesNamingTheEmail()
    {
        // Arrange
        repository.Setup(x => x.FindByEmailAsync("obras@andina.co", It.IsAny<CancellationToken>())).ReturnsAsync(User(Existing, false));

        // Act
        var exception = await Assert.ThrowsAsync<CodeDesignPlusException>(() => Handler().Handle(Command(), CancellationToken.None).AsTask());

        // Assert
        Assert.Equal((Errors.UserEmailBelongsToDeactivatedAccount.GetCode(), 0), (exception.Code, sent.Count));
    }

    [Fact]
    public async Task Handle_RetryAfterTheUserWasCreated_JoinsItAndReturnsItAsNew()
    {
        // Arrange
        repository.Setup(x => x.FindByEmailAsync("obras@andina.co", It.IsAny<CancellationToken>())).ReturnsAsync(User(Requested, true));

        // Act
        var result = await Handler().Handle(Command(), CancellationToken.None);

        // Assert
        Assert.Equal((Requested, false, true), (result.UserId, result.Reused, sent.OfType<AddTenantCommand>().Any()));
    }

    [Fact]
    public async Task Handle_TenantUnknownToTheDirectory_RefusesWithoutJoining()
    {
        // Arrange
        tenants.Setup(x => x.GetSnapshotAsync(Tenant, It.IsAny<CancellationToken>())).ReturnsAsync((CodeDesignPlus.Net.Security.Abstractions.Models.Tenant?)null);

        // Act
        var exception = await Assert.ThrowsAsync<CodeDesignPlusException>(() => Handler().Handle(Command(), CancellationToken.None).AsTask());

        // Assert
        Assert.Equal((Errors.TenantCouldNotBeResolved.GetCode(), false), (exception.Code, sent.OfType<AddTenantCommand>().Any()));
    }
}
