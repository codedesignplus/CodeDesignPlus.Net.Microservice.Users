using CodeDesignPlus.Net.Microservice.Users.Application.User.Commands.AddTenant;
using CodeDesignPlus.Net.Microservice.Users.Application.User.Commands.CreateUser;

namespace CodeDesignPlus.Net.Microservice.Users.Application.User.Commands.FindOrCreateUser;

/// <summary>
/// Handles <see cref="FindOrCreateUserCommand"/> with the same steps a screen takes when it invites someone.
/// </summary>
/// <remarks>
/// <para>
/// An email that already has an account reuses that account (pendings/215), unless an administrator deactivated it by hand:
/// that one is neither reused nor duplicated (pendings/744). An account the system released for having nothing left is
/// reused: it comes back when it gets a role. A reused account is not joined to the tenant here, as the screen does not
/// do it either: it joins the tenant when it gets its role.
/// </para>
/// <para>
/// Otherwise <see cref="CreateUserCommand"/> creates the account —and with it the identity provider account and its
/// email— and <see cref="AddTenantCommand"/> joins it to the tenant, named as the tenant directory names it. Both are
/// idempotent, so a repeated request with the same identifier ends the same way.
/// </para>
/// </remarks>
/// <param name="sender">The mediator, to run the same commands the screens run.</param>
/// <param name="repository">The users.</param>
/// <param name="tenantDirectory">The tenant directory, where the name of the tenant comes from.</param>
public class FindOrCreateUserCommandHandler(ISender sender, IUserRepository repository, ITenantDirectory tenantDirectory) : ICommandHandler<FindOrCreateUserCommand, FindOrCreateUserResult>
{
    /// <inheritdoc/>
    public async ValueTask<FindOrCreateUserResult> Handle(FindOrCreateUserCommand request, CancellationToken cancellationToken)
    {
        ApplicationGuard.IsNull(request, Errors.InvalidRequest);

        var existing = await repository.FindByEmailAsync(request.Email, cancellationToken);

        if (existing is not null && existing.Id != request.Id)
        {
            // The one the system released has nothing tying it and comes back with its role; the one a person deactivated does not.
            ApplicationGuard.IsTrue(!existing.IsActive && existing.ReleasedAt is null, Errors.UserEmailBelongsToDeactivatedAccount.With(request.Email));

            return new FindOrCreateUserResult(existing.Id, existing.FirstName, existing.LastName, existing.Email, true);
        }

        await sender.Send(new CreateUserCommand(request.Id, request.FirstName, request.LastName, request.DisplayName, request.Email, request.Phone, request.DocumentNumber, request.DocumentType, true), cancellationToken);

        var snapshot = await tenantDirectory.GetSnapshotAsync(request.Tenant, cancellationToken);

        ApplicationGuard.IsNull(snapshot, Errors.TenantCouldNotBeResolved);

        await sender.Send(new AddTenantCommand(request.Id, new TenantDto { Id = request.Tenant, Name = snapshot.Name }), cancellationToken);

        var created = await repository.FindAsync<UserAggregate>(request.Id, cancellationToken);

        ApplicationGuard.IsNull(created, Errors.UserNotFound);

        return new FindOrCreateUserResult(created.Id, created.FirstName, created.LastName, created.Email, false);
    }
}
