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
    /// Checks that a role can be given inside a tenant. The platform administrator one never can: it does not hang from any.
    /// </summary>
    /// <param name="role">The role about to be given.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A task that ends when the check passes.</returns>
    /// <exception cref="ForbiddenException">It is the platform administrator role and the signed-in user does not have it.</exception>
    /// <exception cref="CodeDesignPlusException">It is the platform administrator role.</exception>
    Task EnsureCanGiveInTenantAsync(Guid role, CancellationToken cancellationToken);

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

    /// <summary>
    /// Deactivates the stored account of a platform administrator, unless no other one would be left active. It does nothing to any
    /// other account. Call it right before saving the change that deletes or deactivates an active account.
    /// </summary>
    /// <param name="account">The account about to be deleted or deactivated.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A task that ends when the account can be deleted or deactivated.</returns>
    /// <exception cref="CodeDesignPlusException">The account is the last active platform administrator.</exception>
    Task RetireAsync(UserAggregate account, CancellationToken cancellationToken);
}
