using NodaTime;
using CodeDesignPlus.Net.Microservice.Users.Domain;
using CodeDesignPlus.Net.Microservice.Users.Domain.Repositories;
using CodeDesignPlus.Net.Microservice.Users.Domain.ValueObjects;
using CodeDesignPlus.Net.Microservice.Users.Infrastructure.Test.Helpers;
using CodeDesignPlus.Net.Mongo.Extensions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CodeDesignPlus.Net.Microservice.Users.Infrastructure.Test.Repositories;

/// <summary>
/// Retirar una copropiedad purgada, contra un Mongo real: el <c>$pull</c> tiene que quitar solo esa copropiedad y
/// dejar intactas las demas del usuario.
/// </summary>
[Collection(MongoContainerFixture.Collection)]
public class UserRepositoryTest
{
    private readonly IUserRepository repository;

    public UserRepositoryTest(MongoContainerFixture fixture)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Mongo:Enable"] = "true",
                ["Mongo:ConnectionString"] = fixture.ConnectionString,
                ["Mongo:Database"] = $"db-ms-users-{Guid.NewGuid():N}",
                ["Mongo:RegisterHealthCheck"] = "false",
            })
            .Build();

        var services = new ServiceCollection();

        services.AddLogging();
        services.AddMongo<Startup>(configuration);

        this.repository = services.BuildServiceProvider().GetRequiredService<IUserRepository>();
    }

    private async Task<UserAggregate> MemberAsync(params Guid[] tenants)
    {
        var user = UserAggregate.Create(Guid.NewGuid(), "John", "Doe", $"{Guid.NewGuid():N}@example.com", "3107845123", null, "1234567890", new DocumentType(Guid.NewGuid(), "Cédula de Ciudadanía", "CC"), true, DocumentCheckDigitRules.None);

        foreach (var tenant in tenants)
        {
            user.AddTenant(tenant, "Malpelo", Guid.NewGuid());
            user.AddRole(tenant, Guid.NewGuid(), Guid.NewGuid());
        }

        await repository.CreateAsync(user, CancellationToken.None);

        return user;
    }

    private async Task<UserAggregate> AdministratorAsync(Guid role, bool isActive = true)
    {
        var user = UserAggregate.Create(Guid.NewGuid(), "John", "Doe", $"{Guid.NewGuid():N}@example.com", "3107845123", null, "1234567890", new DocumentType(Guid.NewGuid(), "Cédula de Ciudadanía", "CC"), isActive, DocumentCheckDigitRules.None);

        // No operation of the service writes the platform roles: they come stored.
        typeof(UserAggregate).GetProperty(nameof(UserAggregate.Roles))!.SetValue(user, new[] { role.ToString() });

        await repository.CreateAsync(user, CancellationToken.None);

        return user;
    }

    private async Task<bool> IsActiveAsync(UserAggregate user)
    {
        return (await repository.FindAsync<UserAggregate>(user.Id, CancellationToken.None)).IsActive;
    }

    [Fact]
    public async Task DeactivateUnlessLastAsync_AnotherActive_Deactivates()
    {
        // Arrange
        var role = Guid.NewGuid();
        var user = await AdministratorAsync(role);
        var other = await AdministratorAsync(role);

        // Act
        var deactivated = await repository.DeactivateUnlessLastAsync(user.Id, role, CancellationToken.None);

        // Assert
        Assert.Equal((true, false, true), (deactivated, await IsActiveAsync(user), await IsActiveAsync(other)));
    }

    [Fact]
    public async Task DeactivateUnlessLastAsync_TheRestDoNotCount_KeepsItActive()
    {
        // Arrange: one is inactive, another has a different platform role and another has the role only in a tenant.
        var role = Guid.NewGuid();
        var user = await AdministratorAsync(role);
        await AdministratorAsync(role, isActive: false);
        await AdministratorAsync(Guid.NewGuid());
        var tenant = Guid.NewGuid();
        var member = await MemberAsync(tenant);
        await repository.AddRoleAsync(member.Id, tenant, role, Guid.NewGuid(), CancellationToken.None);

        // Act
        var deactivated = await repository.DeactivateUnlessLastAsync(user.Id, role, CancellationToken.None);

        // Assert
        Assert.Equal((false, true), (deactivated, await IsActiveAsync(user)));
    }

    [Fact]
    public async Task DeactivateUnlessLastAsync_TheOnlyTwoAtOnce_NeverLeavesNone()
    {
        for (var round = 0; round < 60; round++)
        {
            // Arrange
            var role = Guid.NewGuid();
            var first = await AdministratorAsync(role);
            var second = await AdministratorAsync(role);

            // Act
            var results = await Task.WhenAll(
                Task.Run(() => repository.DeactivateUnlessLastAsync(first.Id, role, CancellationToken.None)),
                Task.Run(() => repository.DeactivateUnlessLastAsync(second.Id, role, CancellationToken.None)));

            // Assert: at least one stays, and each answer matches what was stored.
            Assert.Contains(false, results);
            Assert.Equal((!results[0], !results[1]), (await IsActiveAsync(first), await IsActiveAsync(second)));
        }
    }

    [Fact]
    public async Task FindByEmailAsync_OtherCaseAndSpaces_FindsTheAccount()
    {
        // Arrange
        var user = await MemberAsync();

        // Act
        var found = await repository.FindByEmailAsync($"  {user.Email.ToUpperInvariant()} ", CancellationToken.None);

        // Assert
        Assert.Equal(user.Id, found?.Id);
    }

    [Fact]
    public async Task FindByEmailAsync_EmailThatOnlyContainsAnother_FindsNothing()
    {
        // Arrange
        var user = await MemberAsync();

        // Act
        var found = await repository.FindByEmailAsync(user.Email[1..], CancellationToken.None);

        // Assert
        Assert.Null(found);
    }

    [Fact]
    public async Task FindByTenantAsync_OnlyItsMembers_IncludingDeletedUsers()
    {
        // Arrange
        var purged = Guid.NewGuid();
        var member = await MemberAsync(purged);
        var outsider = await MemberAsync(Guid.NewGuid());
        var deleted = await MemberAsync(purged);

        deleted.Delete(Guid.NewGuid());

        await repository.UpdateAsync(deleted, CancellationToken.None);

        // Act
        var members = await repository.FindByTenantAsync(purged, CancellationToken.None);

        // Assert
        Assert.Equal(new[] { member.Id, deleted.Id }.Order(), members.Select(x => x.Id).Order());
        Assert.DoesNotContain(members, x => x.Id == outsider.Id);
    }

    [Fact]
    public async Task GetSnapshotPageAsync_ByTenant_OnlyLiveMembersInStableOrder()
    {
        // Arrange
        var tenant = Guid.NewGuid();
        var first = await MemberAsync(tenant);
        var second = await MemberAsync(tenant);
        var third = await MemberAsync(tenant);
        var outsider = await MemberAsync(Guid.NewGuid());
        var deleted = await MemberAsync(tenant);

        deleted.Delete(Guid.NewGuid());

        await repository.UpdateAsync(deleted, CancellationToken.None);

        var expected = new[] { first.Id, second.Id, third.Id }.Order().ToList();

        // Act
        var page1 = await repository.GetSnapshotPageAsync(tenant, 1, 2, CancellationToken.None);
        var page2 = await repository.GetSnapshotPageAsync(tenant, 2, 2, CancellationToken.None);

        // Assert
        Assert.Equal(expected, page1.Concat(page2).Select(x => x.Id));
        Assert.Equal(2, page1.Count);
        Assert.DoesNotContain(page1.Concat(page2), x => x.Id == outsider.Id || x.Id == deleted.Id);
    }

    [Fact]
    public async Task GetSnapshotPageAsync_AllTenants_IncludesUsersOfEveryTenant()
    {
        // Arrange
        var one = await MemberAsync(Guid.NewGuid());
        var other = await MemberAsync(Guid.NewGuid());

        // Act
        var page = await repository.GetSnapshotPageAsync(null, 1, 100, CancellationToken.None);

        // Assert
        Assert.Contains(page, x => x.Id == one.Id);
        Assert.Contains(page, x => x.Id == other.Id);
    }

    [Fact]
    public async Task RemoveTenantAsync_Member_RemovesOnlyThatTenant()
    {
        // Arrange
        var purged = Guid.NewGuid();
        var kept = Guid.NewGuid();
        var member = await MemberAsync(purged, kept);

        // Act
        var removed = await repository.RemoveTenantAsync(member.Id, purged, CancellationToken.None);

        // Assert
        var after = await repository.FindAsync<UserAggregate>(member.Id, CancellationToken.None);

        Assert.True(removed);
        Assert.Equal([kept], after.Tenants.Select(x => x.Id));
        Assert.Single(after.Tenants.Single().Roles);
    }

    [Fact]
    public async Task SetTenantPurgeAfterAsync_MarkAndUnmark_TouchesOnlyThatTenant()
    {
        // Arrange
        var deleted = Guid.NewGuid();
        var kept = Guid.NewGuid();
        var member = await MemberAsync(deleted, kept);
        var purgeAfter = Instant.FromUnixTimeMilliseconds(SystemClock.Instance.GetCurrentInstant().ToUnixTimeMilliseconds()) + Duration.FromDays(30);

        // Act
        var marked = await repository.SetTenantPurgeAfterAsync(member.Id, deleted, purgeAfter, CancellationToken.None);
        var afterMark = await repository.FindAsync<UserAggregate>(member.Id, CancellationToken.None);

        await repository.SetTenantPurgeAfterAsync(member.Id, deleted, null, CancellationToken.None);
        var afterUnmark = await repository.FindAsync<UserAggregate>(member.Id, CancellationToken.None);

        // Assert
        Assert.True(marked);
        Assert.Equal(purgeAfter, afterMark.Tenants.Single(x => x.Id == deleted).PurgeAfter);
        Assert.Null(afterMark.Tenants.Single(x => x.Id == kept).PurgeAfter);
        Assert.Single(afterMark.Tenants.Single(x => x.Id == deleted).Roles);
        Assert.Null(afterUnmark.Tenants.Single(x => x.Id == deleted).PurgeAfter);
    }

    [Fact]
    public async Task RemoveTenantAsync_NotAMember_ReturnsFalse()
    {
        // Arrange
        var member = await MemberAsync(Guid.NewGuid());

        // Act
        var removed = await repository.RemoveTenantAsync(member.Id, Guid.NewGuid(), CancellationToken.None);

        // Assert
        Assert.False(removed);
    }
}
