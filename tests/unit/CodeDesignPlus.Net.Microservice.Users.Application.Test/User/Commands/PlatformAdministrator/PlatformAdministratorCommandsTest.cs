using CodeDesignPlus.Net.Cache.Abstractions;
using CodeDesignPlus.Net.Microservice.Users.Application.User.Commands.AddPlatformAdministrator;
using CodeDesignPlus.Net.Microservice.Users.Application.User.Commands.RemovePlatformAdministrator;
using CodeDesignPlus.Net.Microservice.Users.Application.User.Commands.RemoveRole;
using CodeDesignPlus.Net.Microservice.Users.Domain.DomainEvents;

namespace CodeDesignPlus.Net.Microservice.Users.Application.Test.User.Commands.PlatformAdministrator;

/// <summary>
/// Giving and removing the platform administrator role, which does not hang from any tenant.
/// </summary>
public class PlatformAdministratorCommandsTest
{
    private static readonly Guid Role = Guid.NewGuid();
    private static readonly Guid TenantId = Guid.NewGuid();

    private readonly Mock<IUserRepository> repository = new();
    private readonly Mock<IUserContext> context = new();
    private readonly Mock<ICacheManager> cache = new();
    private readonly List<IDomainEvent> events = [];
    private readonly IPubSub pubsub;
    private readonly UserAggregate caller = NewUser();
    private readonly UserAggregate target = NewUser();

    public PlatformAdministratorCommandsTest()
    {
        SetPlatformRoles(this.caller, Role);

        this.context.SetupGet(x => x.IdUser).Returns(this.caller.Id);

        foreach (var user in new[] { this.caller, this.target })
        {
            this.repository.Setup(x => x.FindAsync<UserAggregate>(user.Id, It.IsAny<CancellationToken>())).ReturnsAsync(user);
        }

        var bus = new Mock<IPubSub>();

        bus.Setup(x => x.PublishAsync(It.IsAny<IReadOnlyList<IDomainEvent>>(), It.IsAny<CancellationToken>()))
            .Callback<IReadOnlyList<IDomainEvent>, CancellationToken>((published, _) => this.events.AddRange(published))
            .Returns(Task.CompletedTask);

        this.pubsub = bus.Object;
        this.SetResult(RoleAssignmentResult.Applied);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Change_CallerIsNotPlatformAdministrator_IsForbiddenAndWritesNothing(bool give)
    {
        // Arrange
        SetPlatformRoles(this.caller);

        // Act
        var exception = await Assert.ThrowsAsync<ForbiddenException>(() => this.RunAsync(give, this.target.Id));

        // Assert
        Assert.Equal(Errors.PlatformAdministratorRoleIsRestricted.Code, exception.Code);
        this.VerifyWrites(Times.Never());
        Assert.Empty(this.events);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Change_AccountDoesNotExist_IsRejected(bool give)
    {
        // Act
        var exception = await Assert.ThrowsAsync<CodeDesignPlusException>(() => this.RunAsync(give, Guid.NewGuid()));

        // Assert
        Assert.Equal(Errors.UserNotFound.Code, exception.Code);
        this.VerifyWrites(Times.Never());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Change_Applied_IsSignedByTheSessionAndForgetsTheRoles(bool give)
    {
        // Act
        await this.RunAsync(give, this.target.Id);

        // Assert
        this.VerifyWrites(Times.Once());
        this.cache.Verify(x => x.RemoveAsync(this.target.Id.ToString()), Times.Once);
        this.cache.Verify(x => x.RemoveGlobalAsync(RoleCacheKeys.Snapshot(this.target.Id)), Times.Once);
    }

    [Theory]
    [InlineData(RoleAssignmentResult.Applied)]
    [InlineData(RoleAssignmentResult.NothingToDo)]
    public async Task Add_ActiveAccount_AnnouncesTheRoleWithoutTenant(RoleAssignmentResult result)
    {
        // Arrange: repeating it announces it again, so the group of the identity provider catches up.
        this.SetResult(result);

        // Act
        await this.RunAsync(true, this.target.Id);

        // Assert
        var added = Assert.IsType<RoleAddedToUserDomainEvent>(Assert.Single(this.events));

        Assert.Equal((this.target.Id, Guid.Empty, Role), (added.AggregateId, added.TenantId, added.Role));
    }

    [Fact]
    public async Task Add_AccountIsNotActive_IsRejected()
    {
        // Arrange
        this.SetResult(RoleAssignmentResult.AccountNotActive);

        // Act
        var exception = await Assert.ThrowsAsync<CodeDesignPlusException>(() => this.RunAsync(true, this.target.Id));

        // Assert
        Assert.Equal(Errors.PlatformAdministratorMustBeActive.Code, exception.Code);
        Assert.Empty(this.events);
    }

    [Fact]
    public async Task Remove_LastOne_IsRejected()
    {
        // Arrange
        this.SetResult(RoleAssignmentResult.LastHolder);

        // Act
        var exception = await Assert.ThrowsAsync<CodeDesignPlusException>(() => this.RunAsync(false, this.caller.Id));

        // Assert
        Assert.Equal(Errors.LastPlatformAdministratorCannotBeRemoved.Code, exception.Code);
        Assert.Equal(Layer.Application, exception.Layer);
        Assert.Empty(this.events);
    }

    [Fact]
    public async Task Remove_DidNotHaveIt_AnnouncesNothing()
    {
        // Arrange
        this.SetResult(RoleAssignmentResult.NothingToDo);

        // Act
        await this.RunAsync(false, this.target.Id);

        // Assert
        Assert.Empty(this.events);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Remove_Applied_TellsIfTheRoleIsLeftInATenant(bool left)
    {
        // Arrange
        if (left)
        {
            this.target.AddTenant(TenantId, "Tenant", this.target.Id);
            this.target.AddRole(TenantId, Role, this.target.Id);
        }

        // Act
        await this.RunAsync(false, this.target.Id);

        // Assert
        var removed = Assert.IsType<RoleRemovedToUserDomainEvent>(Assert.Single(this.events));

        Assert.Equal((this.target.Id, Guid.Empty, Role, left), (removed.AggregateId, removed.TenantId, removed.Role, removed.StillHasItElsewhere));
    }

    [Fact]
    public async Task Remove_AccountWithoutTenants_IsKept()
    {
        // Act
        await this.RunAsync(false, this.target.Id);

        // Assert
        Assert.True(this.target.IsActive);
        this.repository.Verify(x => x.DeleteAsync<UserAggregate>(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        this.repository.Verify(x => x.UpdateAsync(It.IsAny<UserAggregate>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task RemoveRole_InATenantFromAPlatformAdministrator_SaysItIsLeftElsewhere()
    {
        // Arrange: the group is global, so leaving it would undo the platform role.
        SetPlatformRoles(this.target, Role);
        this.repository.Setup(x => x.RemoveRoleAsync(this.target.Id, TenantId, Role, It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(RoleAssignmentResult.Applied);

        // Act
        await new RemoveRoleCommandHandler(this.repository.Object, this.Policy(), this.pubsub, this.cache.Object)
            .Handle(new RemoveRoleCommand(this.target.Id, TenantId, Role, this.caller.Id), CancellationToken.None);

        // Assert
        Assert.True(Assert.IsType<RoleRemovedToUserDomainEvent>(Assert.Single(this.events)).StillHasItElsewhere);
    }

    private static Microsoft.Extensions.Options.IOptions<RoleAssignmentOptions> RoleOptions()
    {
        return Microsoft.Extensions.Options.Options.Create(new RoleAssignmentOptions { AdministrationRole = Guid.NewGuid(), PlatformAdministratorRole = Role });
    }

    private PlatformAdministratorRolePolicy Policy()
    {
        return new PlatformAdministratorRolePolicy(this.repository.Object, this.context.Object, RoleOptions());
    }

    private async Task RunAsync(bool give, Guid id)
    {
        if (give)
        {
            await new AddPlatformAdministratorCommandHandler(this.repository.Object, this.Policy(), this.context.Object, RoleOptions(), this.pubsub, this.cache.Object)
                .Handle(new AddPlatformAdministratorCommand(id), CancellationToken.None);

            return;
        }

        await new RemovePlatformAdministratorCommandHandler(this.repository.Object, this.Policy(), this.context.Object, RoleOptions(), this.pubsub, this.cache.Object)
            .Handle(new RemovePlatformAdministratorCommand(id), CancellationToken.None);
    }

    // Only the change signed by the caller answers: any other author gets the default result and is not counted.
    private void SetResult(RoleAssignmentResult result)
    {
        this.repository.Setup(x => x.AddPlatformRoleAsync(It.IsAny<Guid>(), Role, this.caller.Id, It.IsAny<CancellationToken>())).ReturnsAsync(result);
        this.repository.Setup(x => x.RemovePlatformRoleUnlessLastAsync(It.IsAny<Guid>(), Role, this.caller.Id, It.IsAny<CancellationToken>())).ReturnsAsync(result);
    }

    private void VerifyWrites(Times times)
    {
        var writes = this.repository.Invocations.Count(x => x.Method.Name is nameof(IUserRepository.AddPlatformRoleAsync) or nameof(IUserRepository.RemovePlatformRoleUnlessLastAsync) && x.Arguments[1].Equals(Role) && x.Arguments[2].Equals(this.caller.Id));

        Assert.True(times.Validate(writes), $"{writes} writes");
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
