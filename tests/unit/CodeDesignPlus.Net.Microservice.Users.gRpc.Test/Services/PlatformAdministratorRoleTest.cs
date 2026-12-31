using CodeDesignPlus.Net.Exceptions;

namespace CodeDesignPlus.Net.Microservice.Users.gRpc.Test.Services;

/// <summary>
/// The platform administrator role is never given or removed between services.
/// </summary>
public class PlatformAdministratorRoleTest
{
    private readonly Mock<IMediator> mediator = new();

    [Fact]
    public async Task AddGroupToUser_PlatformAdministratorRole_IsDenied()
    {
        // Arrange
        var request = new AddGroupRequest { Id = Guid.NewGuid().ToString(), Role = RoleOptions.PlatformAdministrator.ToString(), Tenant = Guid.NewGuid().ToString() };

        // Act
        var exception = await Assert.ThrowsAsync<RpcException>(() => this.Service().AddGroupToUser(request, Context()));

        // Assert
        this.VerifyDenied(exception);
    }

    [Fact]
    public async Task RemoveGroupFromUser_PlatformAdministratorRole_IsDenied()
    {
        // Arrange
        var request = new RemoveGroupRequest { Id = Guid.NewGuid().ToString(), Role = RoleOptions.PlatformAdministrator.ToString(), Tenant = Guid.NewGuid().ToString() };

        // Act
        var exception = await Assert.ThrowsAsync<RpcException>(() => this.Service().RemoveGroupFromUser(request, Context()));

        // Assert
        this.VerifyDenied(exception);
    }

    private UserService Service() => new(this.mediator.Object, RoleOptions.Create());

    private void VerifyDenied(RpcException exception)
    {
        Assert.Equal(StatusCode.PermissionDenied, exception.StatusCode);
        Assert.Equal(Application.Errors.PlatformAdministratorRoleIsRestricted.Code, exception.Trailers.GetValue("Code"));
        Assert.Empty(this.mediator.Invocations);
    }

    private static ServerCallContext Context() => TestServerCallContext.Create(
        "Roles", null, DateTime.UtcNow.AddMinutes(1), [], CancellationToken.None, "127.0.0.1", null, null, _ => Task.CompletedTask, () => null, _ => { });
}
