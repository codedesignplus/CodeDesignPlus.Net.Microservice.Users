using CodeDesignPlus.Net.Cache.Abstractions;
using CodeDesignPlus.Net.Microservice.Users.Application.User.Commands.AddRole;
using CodeDesignPlus.Net.Microservice.Users.Application.User.Commands.RemoveRole;
using CodeDesignPlus.Net.Microservice.Users.Application.User.Commands.RemoveTenant;

namespace CodeDesignPlus.Net.Microservice.Users.Application.Test.User.Services;

/// <summary>
/// Only a platform administrator gives or removes that role, through every command that changes roles.
/// </summary>
public class PlatformAdministratorRoleTest
{
    private static readonly Guid PlatformAdministrator = Guid.NewGuid();
    private static readonly Guid Administration = Guid.NewGuid();
    private static readonly Guid TenantId = Guid.NewGuid();

    private readonly Mock<IUserRepository> repository = new();
    private readonly Mock<IUserContext> context = new();
    private readonly Mock<IPubSub> pubsub = new();
    private readonly UserAggregate caller = NewUser();
    private readonly UserAggregate target = NewUser();

    public PlatformAdministratorRoleTest()
    {
        this.context.SetupGet(x => x.IdUser).Returns(this.caller.Id);

        // The groups of the token say yes in every test: they must not count.
        this.context.SetupGet(x => x.Roles).Returns([PlatformAdministrator.ToString()]);

        foreach (var user in new[] { this.caller, this.target })
        {
            this.repository.Setup(x => x.FindAsync<UserAggregate>(user.Id, It.IsAny<CancellationToken>())).ReturnsAsync(user);
        }

        this.repository.Setup(x => x.AddRoleAsync(this.target.Id, TenantId, It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(RoleAssignmentResult.Applied);
        this.repository.Setup(x => x.RemoveRoleAsync(this.target.Id, TenantId, It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(RoleAssignmentResult.Applied);
    }

    [Theory]
    [InlineData("add")]
    [InlineData("remove")]
    [InlineData("leave")]
    public async Task Change_CallerIsNotPlatformAdministrator_IsForbiddenAndWritesNothing(string change)
    {
        // Act
        var exception = await Assert.ThrowsAsync<ForbiddenException>(() => this.RunAsync(change, PlatformAdministrator));

        // Assert
        Assert.Equal(Errors.PlatformAdministratorRoleIsRestricted.Code, exception.Code);
        this.VerifyNothingWritten();
    }

    [Theory]
    [InlineData("add")]
    [InlineData("remove")]
    [InlineData("leave")]
    public async Task Change_CallerHasTheRoleOnlyInsideATenant_IsForbidden(string change)
    {
        // Arrange
        this.caller.AddTenant(TenantId, "Tenant", this.caller.Id);
        this.caller.AddRole(TenantId, PlatformAdministrator, this.caller.Id);

        // Act & Assert
        await Assert.ThrowsAsync<ForbiddenException>(() => this.RunAsync(change, PlatformAdministrator));
        this.VerifyNothingWritten();
    }

    [Fact]
    public async Task AddRole_CallerIsPlatformAdministrator_IsNotGivenInsideATenant()
    {
        // Arrange
        SetPlatformRoles(this.caller, PlatformAdministrator);

        // Act
        var exception = await Assert.ThrowsAsync<CodeDesignPlusException>(() => this.RunAsync("add", PlatformAdministrator));

        // Assert: a business rule, not a lack of permission.
        Assert.Equal(Errors.PlatformAdministratorRoleIsNotGivenInATenant.Code, exception.Code);
        this.VerifyNothingWritten();
    }

    [Theory]
    [InlineData("remove")]
    [InlineData("leave")]
    public async Task Change_CallerIsPlatformAdministrator_Applies(string change)
    {
        // Arrange
        SetPlatformRoles(this.caller, PlatformAdministrator);

        // Act
        await this.RunAsync(change, PlatformAdministrator);

        // Assert
        this.pubsub.Verify(x => x.PublishAsync(It.IsAny<IReadOnlyList<IDomainEvent>>(), It.IsAny<CancellationToken>()), Times.AtLeastOnce);
    }

    [Theory]
    [InlineData("add")]
    [InlineData("remove")]
    [InlineData("leave")]
    public async Task Change_AnyOtherRole_StaysOpen(string change)
    {
        // Act
        await this.RunAsync(change, Administration);

        // Assert
        this.pubsub.Verify(x => x.PublishAsync(It.IsAny<IReadOnlyList<IDomainEvent>>(), It.IsAny<CancellationToken>()), Times.AtLeastOnce);
        this.repository.Verify(x => x.FindAsync<UserAggregate>(this.caller.Id, It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task AddRole_CommandNamesAPlatformAdministratorAsCaller_IsForbidden()
    {
        // Arrange: the target is a platform administrator and the command says it is the one asking.
        SetPlatformRoles(this.target, PlatformAdministrator);

        // Act & Assert
        await Assert.ThrowsAsync<ForbiddenException>(() => this.RunAsync("add", PlatformAdministrator));
        this.VerifyNothingWritten();
    }

    [Fact]
    public async Task EnsureCanChange_NoSignedInUser_IsForbidden()
    {
        // Arrange
        this.context.SetupGet(x => x.IdUser).Returns(Guid.Empty);

        // Act & Assert
        await Assert.ThrowsAsync<ForbiddenException>(() => this.Policy().EnsureCanChangeAsync([PlatformAdministrator], CancellationToken.None));
    }

    [Fact]
    public async Task EnsureCanChange_CallerIsNotInTheDatabase_IsForbidden()
    {
        // Arrange
        this.context.SetupGet(x => x.IdUser).Returns(Guid.NewGuid());

        // Act & Assert
        await Assert.ThrowsAsync<ForbiddenException>(() => this.Policy().EnsureCanChangeAsync([PlatformAdministrator], CancellationToken.None));
    }

    [Fact]
    public async Task EnsureCanChange_CallerIsDeactivated_IsForbidden()
    {
        // Arrange
        SetPlatformRoles(this.caller, PlatformAdministrator);
        this.caller.Release(this.caller.Id);

        // Act & Assert
        await Assert.ThrowsAsync<ForbiddenException>(() => this.Policy().EnsureCanChangeAsync([PlatformAdministrator], CancellationToken.None));
    }

    [Fact]
    public async Task EnsureCanChange_OneOfTheRolesIsThePlatformAdministrator_IsForbidden()
    {
        // Act & Assert
        await Assert.ThrowsAsync<ForbiddenException>(() => this.Policy().EnsureCanChangeAsync([Administration, PlatformAdministrator], CancellationToken.None));
    }

    private PlatformAdministratorRolePolicy Policy()
    {
        return new PlatformAdministratorRolePolicy(this.repository.Object, this.context.Object, Microsoft.Extensions.Options.Options.Create(new RoleAssignmentOptions { AdministrationRole = Administration, PlatformAdministratorRole = PlatformAdministrator }));
    }

    private async Task RunAsync(string change, Guid role)
    {
        var cache = Mock.Of<ICacheManager>();

        switch (change)
        {
            case "add":
                // IdUser is the target on purpose: who asks is not what the command says.
                await new AddRoleCommandHandler(this.repository.Object, this.Policy(), Mock.Of<ITenantDirectory>(), this.pubsub.Object, cache)
                    .Handle(new AddRoleCommand(this.target.Id, TenantId, role, this.target.Id), CancellationToken.None);
                break;
            case "remove":
                await new RemoveRoleCommandHandler(this.repository.Object, this.Policy(), this.pubsub.Object, cache)
                    .Handle(new RemoveRoleCommand(this.target.Id, TenantId, role, this.target.Id), CancellationToken.None);
                break;
            default:
                this.target.AddTenant(TenantId, "Tenant", this.target.Id);
                this.target.AddRole(TenantId, role, this.target.Id);

                await new RemoveTenantCommandHandler(this.repository.Object, this.Policy(), this.context.Object, this.pubsub.Object, cache)
                    .Handle(new RemoveTenantCommand(this.target.Id, TenantId), CancellationToken.None);
                break;
        }
    }

    private void VerifyNothingWritten()
    {
        this.repository.Verify(x => x.AddRoleAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        this.repository.Verify(x => x.RemoveRoleAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        this.repository.Verify(x => x.UpdateAsync(It.IsAny<UserAggregate>(), It.IsAny<CancellationToken>()), Times.Never);
        this.pubsub.Verify(x => x.PublishAsync(It.IsAny<IReadOnlyList<IDomainEvent>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    // The platform roles are only written by the repository, which is a mock here.
    private static void SetPlatformRoles(UserAggregate user, params Guid[] roles)
    {
        typeof(UserAggregate).GetProperty(nameof(UserAggregate.Roles))!.SetValue(user, roles.Select(x => x.ToString()).ToArray());
    }

    private static UserAggregate NewUser()
    {
        return UserAggregate.Create(Guid.NewGuid(), "John", "Doe", "john@fake.com", "1234567890", "JD", "1234567890", new DocumentType(Guid.NewGuid(), "Cédula de Ciudadanía", "CC"), true, DocumentCheckDigitRules.None);
    }
}
