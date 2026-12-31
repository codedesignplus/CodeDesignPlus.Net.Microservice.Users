namespace CodeDesignPlus.Net.Microservice.Users.Application.User.Services;

/// <summary>
/// Lets only a platform administrator give or remove that role and change the account of another one.
/// </summary>
/// <remarks>
/// The signed-in user comes from the token and its roles from the database: the platform ones, in
/// <see cref="UserAggregate.Roles"/>. <c>IUserContext.Roles</c> has groups of the identity provider, and the same role inside
/// a tenant does not make anyone an administrator of the platform.
/// </remarks>
/// <param name="repository">The user repository.</param>
/// <param name="user">The signed-in user.</param>
/// <param name="options">The roles this service knows by configuration.</param>
public sealed class PlatformAdministratorRolePolicy(IUserRepository repository, IUserContext user, IOptions<RoleAssignmentOptions> options) : IPlatformAdministratorRolePolicy
{
    /// <inheritdoc/>
    public async Task EnsureCanChangeAsync(IReadOnlyCollection<Guid> roles, CancellationToken cancellationToken)
    {
        if (!roles.Contains(options.Value.PlatformAdministratorRole))
        {
            return;
        }

        if (!await this.IsPlatformAdministratorAsync(user.IdUser, cancellationToken))
        {
            throw new ForbiddenException(Errors.PlatformAdministratorRoleIsRestricted);
        }
    }

    /// <inheritdoc/>
    public async Task EnsureCanGiveInTenantAsync(Guid role, CancellationToken cancellationToken)
    {
        await this.EnsureCanChangeAsync([role], cancellationToken);

        ApplicationGuard.IsTrue(role == options.Value.PlatformAdministratorRole, Errors.PlatformAdministratorRoleIsNotGivenInATenant);
    }

    /// <inheritdoc/>
    public async Task EnsureCanChangeAccountAsync(UserAggregate account, CancellationToken cancellationToken)
    {
        // The signed-in user is only read when the account needs it: any other one costs nothing.
        if (!this.HasPlatformAdministratorRole(account))
        {
            return;
        }

        var allowed = account.Id == user.IdUser ? account.IsActive : await this.IsPlatformAdministratorAsync(user.IdUser, cancellationToken);

        if (!allowed)
        {
            throw new ForbiddenException(Errors.PlatformAdministratorAccountIsRestricted);
        }
    }

    /// <inheritdoc/>
    public async Task EnsureCanChangeAccountAsync(Guid id, CancellationToken cancellationToken)
    {
        var account = await repository.FindAsync<UserAggregate>(id, cancellationToken);

        if (account is not null)
        {
            await this.EnsureCanChangeAccountAsync(account, cancellationToken);
        }
    }

    /// <inheritdoc/>
    public async Task RetireAsync(UserAggregate account, CancellationToken cancellationToken)
    {
        if (!this.HasPlatformAdministratorRole(account))
        {
            return;
        }

        var retired = await repository.DeactivateUnlessLastAsync(account.Id, options.Value.PlatformAdministratorRole, cancellationToken);

        ApplicationGuard.IsFalse(retired, Errors.LastPlatformAdministratorCannotBeRemoved);
    }

    private async Task<bool> IsPlatformAdministratorAsync(Guid id, CancellationToken cancellationToken)
    {
        // Without a signed-in user (a worker, a call between services) there is nobody to ask for.
        if (id == Guid.Empty)
        {
            return false;
        }

        var aggregate = await repository.FindAsync<UserAggregate>(id, cancellationToken);

        return aggregate is { IsActive: true } && this.HasPlatformAdministratorRole(aggregate);
    }

    private bool HasPlatformAdministratorRole(UserAggregate aggregate)
    {
        return aggregate.Roles.Any(role => Guid.TryParse(role, out var value) && value == options.Value.PlatformAdministratorRole);
    }
}
