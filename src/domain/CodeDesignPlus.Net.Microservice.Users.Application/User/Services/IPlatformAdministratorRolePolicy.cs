namespace CodeDesignPlus.Net.Microservice.Users.Application.User.Services;

/// <summary>
/// Decides who can give or remove the platform administrator role (<see cref="RoleAssignmentOptions.PlatformAdministratorRole"/>)
/// and who can change the account of someone who has it.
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

    /// <summary>
    /// Checks that the signed-in user can change or delete an account. Every account but the one of a platform administrator passes.
    /// </summary>
    /// <param name="account">The account, as it is stored.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A task that ends when the check passes.</returns>
    /// <exception cref="ForbiddenException">The account is of a platform administrator and the signed-in user is not one.</exception>
    Task EnsureCanChangeAccountAsync(UserAggregate account, CancellationToken cancellationToken);

    /// <summary>
    /// The same check for a caller that has not read the account. An account that does not exist passes: the operation reports it.
    /// </summary>
    /// <param name="id">The identifier of the account.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A task that ends when the check passes.</returns>
    /// <exception cref="ForbiddenException">The account is of a platform administrator and the signed-in user is not one.</exception>
    Task EnsureCanChangeAccountAsync(Guid id, CancellationToken cancellationToken);
}
