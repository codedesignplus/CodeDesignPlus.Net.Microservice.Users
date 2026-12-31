namespace CodeDesignPlus.Net.Microservice.Users.Application.User.Services;

/// <summary>
/// Decides who can give or remove the platform administrator role (<see cref="RoleAssignmentOptions.PlatformAdministratorRole"/>).
/// </summary>
public interface IPlatformAdministratorRolePolicy
{
    /// <summary>
    /// Checks that the signed-in user can change the given roles of a user. Every role but the platform administrator one passes.
    /// </summary>
    /// <param name="roles">The roles about to be given or removed.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A task that ends when the check passes.</returns>
    /// <exception cref="ForbiddenException">The change includes the platform administrator role and the signed-in user does not have it.</exception>
    Task EnsureCanChangeAsync(IReadOnlyCollection<Guid> roles, CancellationToken cancellationToken);
}
