using System.Collections.Concurrent;
using System.Security.Claims;
using CodeDesignPlus.Net.Core.Abstractions;
using CodeDesignPlus.Net.Microservice.Users.Domain;
using CodeDesignPlus.Net.Microservice.Users.Domain.DomainEvents;
using CodeDesignPlus.Net.Microservice.Users.Domain.Repositories;
using CodeDesignPlus.Net.Microservice.Users.Rest.Test.Helpers;
using CodeDesignPlus.Net.PubSub.Abstractions;
using CodeDesignPlus.Net.Security.Abstractions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.DependencyInjection;
using ClaimTypes = CodeDesignPlus.Net.Security.Abstractions.ClaimTypes;

namespace CodeDesignPlus.Net.Microservice.Users.Rest.Test.Controllers;

/// <summary>
/// Giving and removing the platform administrator role over HTTP, as the person each test chooses.
/// </summary>
public class PlatformAdministratorTest : ServerBase<Program>, IClassFixture<Server<Program>>
{
    private static readonly Guid Role = Guid.Parse("20000000-0000-0000-0000-000000000010");
    private static readonly Guid Tenant = Guid.Parse("20d2459d-674e-476e-adb4-dcb0f7a224fa");
    private static readonly Session Signed = new();
    private static readonly RecordingBus Bus = new();

    public PlatformAdministratorTest(Server<Program> server) : base(server)
    {
        server.InMemoryCollection = x =>
        {
            x.Add("Vault:Enable", "false");
            x.Add("Vault:Address", "http://localhost:8200");
            x.Add("Vault:Token", "root");
            x.Add("Solution", "CodeDesignPlus");
            x.Add("AppName", "my-test");
            x.Add("RabbitMQ:UserName", "guest");
            x.Add("RabbitMQ:Password", "guest");
            x.Add("ServiceBus:Enable", "false");
            x.Add("RabbitMQ:RetryInterval", "5000");
            x.Add("Security:ValidAudiences:0", Guid.NewGuid().ToString());
            x.Add("Security:ValidIssuer", "https://login.microsoftonline.com/00000000-0000-0000-0000-000000000000/v2.0");
        };

        server.ConfigureServices = services =>
        {
            services.AddSingleton<ITenantDirectory, FakeTenantDirectory>();
            services.AddSingleton<IClaimsTransformation>(Signed);
            services.AddSingleton<IPubSub>(Bus);
        };
    }

    private IUserRepository Repository => this.Services.GetRequiredService<IUserRepository>();

    [Fact]
    public async Task Give_CallerIsPlatformAdministrator_AppliesAndIsSeenAtOnce()
    {
        // Arrange: reading the account leaves it in the cache.
        var caller = await this.StoreAsync(administrator: true);
        var target = await this.StoreAsync();
        Signed.IdUser = caller;
        Assert.DoesNotContain(Role.ToString(), await this.ReadAsync(target));

        // Act
        var response = await this.SendAsync(HttpMethod.Post, target);
        var repeated = await this.SendAsync(HttpMethod.Post, target);

        // Assert
        Assert.Equal((HttpStatusCode.NoContent, HttpStatusCode.NoContent), (response.StatusCode, repeated.StatusCode));
        Assert.Contains(Role.ToString(), await this.ReadAsync(target));

        var stored = await this.Repository.FindAsync<UserAggregate>(target, CancellationToken.None);

        Assert.Equal([Role.ToString()], stored.Roles);
        Assert.Equal(caller, stored.UpdatedBy);
        Assert.All(Bus.Events.OfType<RoleAddedToUserDomainEvent>().Where(x => x.AggregateId == target), x => Assert.Equal((Guid.Empty, Role), (x.TenantId, x.Role)));
        Assert.Contains(Bus.Events.OfType<RoleAddedToUserDomainEvent>(), x => x.AggregateId == target);
    }

    [Fact]
    public async Task Remove_FromOneselfWithAnotherLeft_AppliesAndKeepsTheAccount()
    {
        // Arrange
        await this.StoreAsync(administrator: true);
        var caller = await this.StoreAsync(administrator: true);
        Signed.IdUser = caller;

        // Act
        var response = await this.SendAsync(HttpMethod.Delete, caller);
        var afterwards = await this.SendAsync(HttpMethod.Post, caller);

        // Assert: from then on the caller cannot use the operation.
        var stored = await this.Repository.FindAsync<UserAggregate>(caller, CancellationToken.None);

        Assert.Equal((HttpStatusCode.NoContent, HttpStatusCode.Forbidden), (response.StatusCode, afterwards.StatusCode));
        Assert.Empty(stored.Roles);
        Assert.True(stored.IsActive);
        Assert.Contains(Bus.Events.OfType<RoleRemovedToUserDomainEvent>(), x => x.AggregateId == caller && x.TenantId == Guid.Empty && !x.StillHasItElsewhere);
    }

    [Fact]
    public async Task Remove_LastOne_Returns400()
    {
        // Arrange: the accounts of the other tests are deactivated.
        var caller = await this.StoreAsync(administrator: true);
        Signed.IdUser = caller;
        var others = await this.Repository.GetSnapshotPageAsync(null, 1, 1000, CancellationToken.None);

        foreach (var other in others.Where(x => x.Id != caller && x.Roles.Contains(Role.ToString())))
        {
            await this.Repository.DeactivateUnlessLastAsync(other.Id, Role, CancellationToken.None);
        }

        // Act
        var response = await this.SendAsync(HttpMethod.Delete, caller);

        // Assert
        await AssertErrorAsync(response, HttpStatusCode.BadRequest, "210", "Es el único administrador activo de la plataforma. Nombra otro antes de quitarle el rol a esta cuenta, borrarla o desactivarla.");
        Assert.Equal([Role.ToString()], (await this.Repository.FindAsync<UserAggregate>(caller, CancellationToken.None)).Roles);
    }

    [Theory]
    [InlineData("POST")]
    [InlineData("DELETE")]
    public async Task Change_CallerIsNotPlatformAdministrator_Returns403(string method)
    {
        // Arrange
        Signed.IdUser = await this.StoreAsync();
        var target = await this.StoreAsync(administrator: method == "DELETE");

        // Act
        var response = await this.SendAsync(new HttpMethod(method), target);

        // Assert
        await AssertErrorAsync(response, HttpStatusCode.Forbidden, "208", "Solo un administrador de la plataforma puede dar o quitar este rol.");
        Assert.Equal(method == "DELETE" ? 1 : 0, (await this.Repository.FindAsync<UserAggregate>(target, CancellationToken.None)).Roles.Length);
    }

    [Fact]
    public async Task Give_InactiveOrMissingAccount_Returns400()
    {
        // Arrange
        Signed.IdUser = await this.StoreAsync(administrator: true);
        var inactive = await this.StoreAsync(isActive: false);

        // Act & Assert
        await AssertErrorAsync(await this.SendAsync(HttpMethod.Post, inactive), HttpStatusCode.BadRequest, "211", "Esta cuenta está desactivada. Actívala antes de darle el rol de administrador de la plataforma.");
        await AssertErrorAsync(await this.SendAsync(HttpMethod.Post, Guid.NewGuid()), HttpStatusCode.BadRequest, "203", "No encontramos ese usuario.");
    }

    [Fact]
    public async Task Give_InsideATenant_Returns400()
    {
        // Arrange
        Signed.IdUser = await this.StoreAsync(administrator: true);
        var target = await this.StoreAsync();
        var body = new AddRoleDto { Id = target, TenantId = Tenant, Role = Role };

        // Act
        var response = await this.SendAsync(HttpMethod.Post, target, "role", new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json"));

        // Assert
        await AssertErrorAsync(response, HttpStatusCode.BadRequest, "212", "El rol de administrador de la plataforma no se puede dar dentro de una copropiedad.");
        Assert.Empty((await this.Repository.FindAsync<UserAggregate>(target, CancellationToken.None)).Tenants);
    }

    private async Task<Guid> StoreAsync(bool administrator = false, bool isActive = true)
    {
        var user = UserAggregate.Create(Guid.NewGuid(), "Joe", "Doe", $"joe.{Guid.NewGuid():N}@fake.com", "+573001234567", "Joe Doe", "1023456781", new Domain.ValueObjects.DocumentType(Guid.NewGuid(), "Cédula de Ciudadanía", "CC"), isActive, Domain.ValueObjects.DocumentCheckDigitRules.None);

        if (administrator)
        {
            typeof(UserAggregate).GetProperty(nameof(UserAggregate.Roles))!.SetValue(user, new[] { Role.ToString() });
        }

        await this.Repository.CreateAsync(user, CancellationToken.None);

        return user.Id;
    }

    private async Task<string> ReadAsync(Guid id)
    {
        var response = await this.SendAsync(HttpMethod.Get, id, string.Empty);

        return await response.Content.ReadAsStringAsync();
    }

    private Task<HttpResponseMessage> SendAsync(HttpMethod method, Guid id, string path = "platform-administrator", HttpContent? content = null)
    {
        var request = new HttpRequestMessage(method, $"http://localhost/api/User/{id}/{path}".TrimEnd('/')) { Content = content };

        request.Headers.Authorization = new AuthenticationHeaderValue("TestAuth");
        request.Headers.Add("X-Tenant", Tenant.ToString());
        request.Headers.Add("Accept-Language", "es");

        return this.Client.SendAsync(request);
    }

    private static async Task AssertErrorAsync(HttpResponseMessage response, HttpStatusCode status, string code, string message)
    {
        var body = await response.Content.ReadAsStringAsync();

        Assert.True(response.StatusCode == status, $"{(int)response.StatusCode}: {body}");
        Assert.Contains($"\"error_code\":\"{code}\"", body);
        Assert.Contains(message, body);
    }

    /// <summary>
    /// The test authentication signs in someone different on every request: this puts the person the test chose.
    /// </summary>
    private sealed class Session : IClaimsTransformation
    {
        public Guid IdUser { get; set; }

        public Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal)
        {
            var claims = principal.Claims.Where(x => x.Type != ClaimTypes.UserId).Append(new Claim(ClaimTypes.UserId, this.IdUser.ToString()));

            return Task.FromResult(new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuthType")));
        }
    }

    private sealed class RecordingBus : IPubSub
    {
        public ConcurrentQueue<IDomainEvent> Events { get; } = new();

        public Task PublishAsync(IDomainEvent @event, CancellationToken cancellationToken) => this.PublishAsync([@event], cancellationToken);

        public Task PublishAsync(IReadOnlyList<IDomainEvent> @event, CancellationToken cancellationToken)
        {
            foreach (var item in @event)
            {
                this.Events.Enqueue(item);
            }

            return Task.CompletedTask;
        }
    }
}
