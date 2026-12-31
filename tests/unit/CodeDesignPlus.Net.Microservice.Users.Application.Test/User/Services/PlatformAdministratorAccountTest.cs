using CodeDesignPlus.Net.Cache.Abstractions;
using CodeDesignPlus.Net.Microservice.Users.Application.User.Commands.AddRole;
using CodeDesignPlus.Net.Microservice.Users.Application.User.Commands.AddTenant;
using CodeDesignPlus.Net.Microservice.Users.Application.User.Commands.DeleteReleasedUser;
using CodeDesignPlus.Net.Microservice.Users.Application.User.Commands.DeleteUser;
using CodeDesignPlus.Net.Microservice.Users.Application.User.Commands.RemovePurgedTenant;
using CodeDesignPlus.Net.Microservice.Users.Application.User.Commands.RemoveRole;
using CodeDesignPlus.Net.Microservice.Users.Application.User.Commands.RemoveTenant;
using CodeDesignPlus.Net.Microservice.Users.Application.User.Commands.UpdateContact;
using CodeDesignPlus.Net.Microservice.Users.Application.User.Commands.UpdateJob;
using CodeDesignPlus.Net.Microservice.Users.Application.User.Commands.UpdatePicture;
using CodeDesignPlus.Net.Microservice.Users.Application.User.Commands.UpdateProfile;
using CodeDesignPlus.Net.Microservice.Users.Application.User.Commands.UpdateUser;

namespace CodeDesignPlus.Net.Microservice.Users.Application.Test.User.Services;

/// <summary>
/// The account of a platform administrator is only changed or deleted by another one, and nothing automatic deletes or
/// deactivates it.
/// </summary>
public class PlatformAdministratorAccountTest
{
    private static readonly Guid PlatformAdministrator = Guid.NewGuid();
    private static readonly Guid Administration = Guid.NewGuid();
    private static readonly Guid TenantId = Guid.NewGuid();
    private static readonly DocumentType Citizenship = new(Guid.NewGuid(), "Cédula de Ciudadanía", "CC");

    private readonly Mock<IUserRepository> repository = new();
    private readonly Mock<IUserContext> context = new();
    private readonly UserAggregate caller = NewUser();
    private readonly UserAggregate target = NewUser();

    public PlatformAdministratorAccountTest()
    {
        this.context.SetupGet(x => x.IdUser).Returns(this.caller.Id);

        // The groups of the token say yes in every test: they must not count.
        this.context.SetupGet(x => x.Roles).Returns([PlatformAdministrator.ToString()]);

        foreach (var user in new[] { this.caller, this.target })
        {
            this.repository.Setup(x => x.FindAsync<UserAggregate>(user.Id, It.IsAny<CancellationToken>())).ReturnsAsync(user);
        }

        this.target.AddTenant(TenantId, "Tenant", this.target.Id);
        this.SetAnotherAdministratorLeft(true);
    }

    public static TheoryData<string> Retirements => ["delete", "update", "profile"];

    public static TheoryData<string> Changes => ["delete", "update", "contact", "job", "profile", "picture", "tenant"];

    [Theory]
    [MemberData(nameof(Changes))]
    public async Task Change_CallerIsNotPlatformAdministrator_IsForbiddenAndWritesNothing(string change)
    {
        // Arrange
        MakePlatformAdministrator(this.target);

        // Act
        var exception = await Assert.ThrowsAsync<ForbiddenException>(() => this.RunAsync(change));

        // Assert
        Assert.Equal(Errors.PlatformAdministratorAccountIsRestricted.Code, exception.Code);
        this.VerifyWrites(Times.Never());
    }

    [Theory]
    [MemberData(nameof(Changes))]
    public async Task Change_CallerIsAnotherPlatformAdministrator_Applies(string change)
    {
        // Arrange
        MakePlatformAdministrator(this.target);
        MakePlatformAdministrator(this.caller);

        // Act
        await this.RunAsync(change);

        // Assert
        this.VerifyWrites(Times.Once());
    }

    [Theory]
    [MemberData(nameof(Changes))]
    public async Task Change_CallerIsTheAccountItself_Applies(string change)
    {
        // Arrange
        MakePlatformAdministrator(this.target);
        this.context.SetupGet(x => x.IdUser).Returns(this.target.Id);

        // Act
        await this.RunAsync(change);

        // Assert: the account was already read, it is not read again.
        this.VerifyWrites(Times.Once());
        this.repository.Verify(x => x.FindAsync<UserAggregate>(this.target.Id, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [MemberData(nameof(Changes))]
    public async Task Change_AnyOtherAccount_AppliesWithoutReadingTheCaller(string change)
    {
        // Act
        await this.RunAsync(change);

        // Assert
        this.VerifyWrites(Times.Once());
        this.repository.Verify(x => x.FindAsync<UserAggregate>(this.caller.Id, It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [MemberData(nameof(Retirements))]
    public async Task Retire_LastPlatformAdministrator_IsRejectedEvenForTheAccountItself(string change)
    {
        // Arrange
        MakePlatformAdministrator(this.target);
        this.context.SetupGet(x => x.IdUser).Returns(this.target.Id);
        this.SetAnotherAdministratorLeft(false);

        // Act
        var exception = await Assert.ThrowsAsync<CodeDesignPlusException>(() => this.RunAsync(change));

        // Assert: a business rule, not a lack of permission.
        Assert.Equal(Errors.LastPlatformAdministratorCannotBeRemoved.Code, exception.Code);
        Assert.Equal(Layer.Application, exception.Layer);
        this.VerifyWrites(Times.Never());
    }

    [Theory]
    [MemberData(nameof(Retirements))]
    public async Task Retire_AnyOtherAccount_DoesNotLookForAdministrators(string change)
    {
        // Arrange
        this.SetAnotherAdministratorLeft(false);

        // Act
        await this.RunAsync(change);

        // Assert
        this.VerifyWrites(Times.Once());
        this.VerifyRetired(Times.Never());
    }

    [Theory]
    [InlineData("update")]
    [InlineData("profile")]
    [InlineData("contact")]
    [InlineData("job")]
    [InlineData("picture")]
    public async Task Edit_LastPlatformAdministratorStaysActive_Applies(string change)
    {
        // Arrange
        MakePlatformAdministrator(this.target);
        this.context.SetupGet(x => x.IdUser).Returns(this.target.Id);
        this.SetAnotherAdministratorLeft(false);

        // Act
        await this.RunAsync(change, isActive: true);

        // Assert
        this.VerifyWrites(Times.Once());
        this.VerifyRetired(Times.Never());
    }

    [Theory]
    [MemberData(nameof(Retirements))]
    public async Task Retire_AccountAlreadyInactive_IsAllowed(string change)
    {
        // Arrange: it no longer counts as an administrator.
        MakePlatformAdministrator(this.target);
        MakePlatformAdministrator(this.caller);
        this.target.Release(this.target.Id);
        this.SetAnotherAdministratorLeft(false);

        // Act
        await this.RunAsync(change);

        // Assert
        this.VerifyWrites(Times.Once());
    }

    [Theory]
    [InlineData("update")]
    [InlineData("profile")]
    public async Task Retire_InvalidData_DoesNotDeactivateTheStoredAccount(string change)
    {
        // Arrange
        MakePlatformAdministrator(this.target);
        MakePlatformAdministrator(this.caller);

        // Act & Assert
        await Assert.ThrowsAsync<CodeDesignPlusException>(() => this.RunAsync(change, firstName: string.Empty));
        this.VerifyRetired(Times.Never());
    }

    [Fact]
    public async Task EnsureCanChangeAccount_ById_ChecksTheStoredAccount()
    {
        // Arrange
        MakePlatformAdministrator(this.target);

        // Act & Assert
        await Assert.ThrowsAsync<ForbiddenException>(() => this.Policy().EnsureCanChangeAccountAsync(this.target.Id, CancellationToken.None));
        await this.Policy().EnsureCanChangeAccountAsync(this.caller.Id, CancellationToken.None);
        await this.Policy().EnsureCanChangeAccountAsync(Guid.NewGuid(), CancellationToken.None);
    }

    [Fact]
    public async Task EnsureCanChangeAccount_OwnDeactivatedAccount_IsForbidden()
    {
        // Arrange
        MakePlatformAdministrator(this.caller);
        this.caller.Release(this.caller.Id);

        // Act & Assert
        await Assert.ThrowsAsync<ForbiddenException>(() => this.Policy().EnsureCanChangeAccountAsync(this.caller, CancellationToken.None));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RemoveRole_LastRoleOfAPlatformAdministratorWithoutSession_KeepsTheAccountActive(bool keepAccount)
    {
        // Arrange: another service removes the last role in the only tenant.
        MakePlatformAdministrator(this.target);
        this.context.SetupGet(x => x.IdUser).Returns(Guid.Empty);
        this.repository.Setup(x => x.RemoveRoleAsync(this.target.Id, TenantId, Administration, It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(RoleAssignmentResult.Applied);

        // Act
        await new RemoveRoleCommandHandler(this.repository.Object, this.Policy(), Mock.Of<IPubSub>(), Mock.Of<ICacheManager>())
            .Handle(new RemoveRoleCommand(this.target.Id, TenantId, Administration, Guid.NewGuid(), keepAccount), CancellationToken.None);

        // Assert: it leaves the tenant and nothing else.
        Assert.Empty(this.target.Tenants);
        this.VerifyKept();
    }

    [Fact]
    public async Task DeleteReleasedUser_AccountThatBecamePlatformAdministrator_IsNotDeleted()
    {
        // Arrange
        this.target.RemoveTenant(TenantId, this.target.Id);
        this.target.Release(this.target.Id);
        MakePlatformAdministrator(this.target);

        // Act
        var deleted = await new DeleteReleasedUserCommandHandler(this.repository.Object, Mock.Of<IPubSub>(), Mock.Of<ICacheManager>())
            .Handle(new DeleteReleasedUserCommand(this.target.Id, Guid.NewGuid()), CancellationToken.None);

        // Assert
        Assert.False(deleted);
        this.repository.Verify(x => x.DeleteAsync<UserAggregate>(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task RemovePurgedTenant_OnlyTenantOfAPlatformAdministrator_KeepsTheAccountActive()
    {
        // Arrange
        MakePlatformAdministrator(this.target);
        this.repository.Setup(x => x.FindByTenantAsync(TenantId, It.IsAny<CancellationToken>())).ReturnsAsync([this.target]);

        // Act
        await new RemovePurgedTenantCommandHandler(this.repository.Object, Mock.Of<IPubSub>(), Mock.Of<ICacheManager>())
            .Handle(new RemovePurgedTenantCommand(TenantId), CancellationToken.None);

        // Assert
        this.VerifyKept();
    }

    [Fact]
    public async Task JoinTenantAndGetRole_PlatformAdministratorWithoutSession_Applies()
    {
        // Arrange: a platform administrator buys a tenant; the worker has no signed-in user.
        MakePlatformAdministrator(this.target);
        this.context.SetupGet(x => x.IdUser).Returns(Guid.Empty);
        this.repository.Setup(x => x.AddTenantAsync(this.target.Id, It.IsAny<Domain.Entities.TenantEntity>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        this.repository.Setup(x => x.AddRoleAsync(this.target.Id, TenantId, Administration, It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(RoleAssignmentResult.Applied);
        var pubsub = new Mock<IPubSub>();

        // Act
        await new AddTenantCommandHandler(this.repository.Object, pubsub.Object, Mock.Of<ICacheManager>())
            .Handle(new AddTenantCommand(this.target.Id, new TenantDto { Id = TenantId, Name = "Tenant" }, true), CancellationToken.None);
        await new AddRoleCommandHandler(this.repository.Object, this.Policy(), Mock.Of<ITenantDirectory>(), pubsub.Object, Mock.Of<ICacheManager>())
            .Handle(new AddRoleCommand(this.target.Id, TenantId, Administration, this.target.Id), CancellationToken.None);

        // Assert
        pubsub.Verify(x => x.PublishAsync(It.IsAny<IReadOnlyList<IDomainEvent>>(), It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    private PlatformAdministratorRolePolicy Policy()
    {
        return new PlatformAdministratorRolePolicy(this.repository.Object, this.context.Object, Microsoft.Extensions.Options.Options.Create(new RoleAssignmentOptions { AdministrationRole = Administration, PlatformAdministratorRole = PlatformAdministrator }));
    }

    private void SetAnotherAdministratorLeft(bool left)
    {
        this.repository.Setup(x => x.DeactivateUnlessLastAsync(this.target.Id, PlatformAdministrator, It.IsAny<CancellationToken>())).ReturnsAsync(left);
    }

    private void VerifyRetired(Times times)
    {
        this.repository.Verify(x => x.DeactivateUnlessLastAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), times);
    }

    private async Task RunAsync(string change, bool isActive = false, string firstName = "Jane")
    {
        var id = this.target.Id;
        var repo = this.repository.Object;
        var policy = this.Policy();
        var user = this.context.Object;
        var pubsub = Mock.Of<IPubSub>();
        var cache = Mock.Of<ICacheManager>();
        var documents = Microsoft.Extensions.Options.Options.Create(new UserDocumentOptions());
        var token = CancellationToken.None;

        switch (change)
        {
            case "delete":
                await new DeleteUsersCommandHandler(repo, policy, user, pubsub, cache).Handle(new DeleteUserCommand(id), token);
                break;
            case "update":
                await new UpdateUserCommandHandler(repo, policy, user, pubsub, cache, documents).Handle(new UpdateUserCommand(id, firstName, "Doe", "Jane Doe", "jane@fake.com", "1234567890", "1234567890", Citizenship, isActive), token);
                break;
            case "contact":
                await new UpdateContactCommandHandler(repo, policy, user, pubsub, cache).Handle(new UpdateContactCommand(id, "Street 1", "City", "State", "Country", "110111", "1234567890", ["jane@fake.com"]), token);
                break;
            case "job":
                await new UpdateJobCommandHandler(repo, policy, user, pubsub, cache).Handle(new UpdateJobCommand(id, "Job", "Company", "Department", "1", "Type", SystemClock.Instance.GetCurrentInstant(), "Office"), token);
                break;
            case "profile":
                await new UpdateProfileCommandHandler(repo, policy, user, pubsub, cache, documents).Handle(new UpdateProfileCommand(id, firstName, "Doe", "Jane Doe", "jane@fake.com", "1234567890", "1234567890", Citizenship, isActive, ContactInfo.Create("Street 1", "City", "State", "Country", "110111", "1234567890", ["jane@fake.com"]), JobInfo.Create("Job", "Company", "Department", "1", "Type", null, "Office")), token);
                break;
            case "picture":
                await new UpdatePictureCommandHandler(repo, policy, user, pubsub, cache).Handle(new UpdatePictureCommand(id, Guid.NewGuid(), "picture.png", "users"), token);
                break;
            case "tenant":
                await new RemoveTenantCommandHandler(repo, policy, user, pubsub, cache).Handle(new RemoveTenantCommand(id, TenantId), token);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(change), change, null);
        }
    }

    private void VerifyWrites(Times times)
    {
        var writes = this.repository.Invocations.Count(x => x.Method.Name is nameof(IUserRepository.UpdateAsync) or nameof(IUserRepository.DeleteAsync));

        Assert.True(times.Validate(writes), $"{writes} writes");
    }

    private void VerifyKept()
    {
        Assert.True(this.target.IsActive);
        Assert.False(this.target.IsDeleted);
        this.repository.Verify(x => x.DeleteAsync<UserAggregate>(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    // The platform roles are only written by the repository, which is a mock here.
    private static void MakePlatformAdministrator(UserAggregate user)
    {
        typeof(UserAggregate).GetProperty(nameof(UserAggregate.Roles))!.SetValue(user, new[] { PlatformAdministrator.ToString() });
    }

    private static UserAggregate NewUser()
    {
        return UserAggregate.Create(Guid.NewGuid(), "John", "Doe", "john@fake.com", "1234567890", "JD", "1234567890", Citizenship, true, DocumentCheckDigitRules.None);
    }
}
