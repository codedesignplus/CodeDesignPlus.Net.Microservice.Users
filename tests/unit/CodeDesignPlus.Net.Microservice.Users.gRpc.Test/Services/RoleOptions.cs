using CodeDesignPlus.Net.Microservice.Users.Application.Options;
using Microsoft.Extensions.Options;

namespace CodeDesignPlus.Net.Microservice.Users.gRpc.Test.Services;

/// <summary>
/// The roles the service knows by configuration.
/// </summary>
internal static class RoleOptions
{
    public static readonly Guid PlatformAdministrator = Guid.NewGuid();

    public static IOptions<RoleAssignmentOptions> Create()
    {
        return Options.Create(new RoleAssignmentOptions { AdministrationRole = Guid.NewGuid(), PlatformAdministratorRole = PlatformAdministrator });
    }
}
