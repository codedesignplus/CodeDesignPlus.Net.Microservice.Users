using CodeDesignPlus.Net.Microservice.Users.Domain.DomainEvents;

namespace CodeDesignPlus.Net.Microservice.Users.Application.User.Commands.RemovePlatformAdministrator;

/// <summary>
/// Quita a una cuenta el rol de administrador de la plataforma, salvo que sea la unica activa que lo tiene.
/// </summary>
/// <remarks>
/// La cuenta se conserva aunque no le quede ninguna copropiedad: quitar este rol no es dar de baja a la persona.
/// </remarks>
/// <param name="repository">El repositorio de usuarios.</param>
/// <param name="rolePolicy">Quien puede quitar el rol.</param>
/// <param name="user">La sesion.</param>
/// <param name="options">Los roles que este servicio conoce por configuracion.</param>
/// <param name="pubsub">El bus de eventos.</param>
/// <param name="cacheManager">La cache de usuarios.</param>
public class RemovePlatformAdministratorCommandHandler(IUserRepository repository, IPlatformAdministratorRolePolicy rolePolicy, IUserContext user, IOptions<RoleAssignmentOptions> options, IPubSub pubsub, ICacheManager cacheManager) : ICommandHandler<RemovePlatformAdministratorCommand>
{
    /// <inheritdoc/>
    public async ValueTask<Unit> Handle(RemovePlatformAdministratorCommand request, CancellationToken cancellationToken)
    {
        ApplicationGuard.IsNull(request, Errors.InvalidRequest);

        var role = options.Value.PlatformAdministratorRole;

        await rolePolicy.EnsureCanChangeAsync([role], cancellationToken);

        var aggregate = await repository.FindAsync<UserAggregate>(request.Id, cancellationToken);

        ApplicationGuard.IsNull(aggregate, Errors.UserNotFound);

        var result = await repository.RemovePlatformRoleUnlessLastAsync(request.Id, role, user.IdUser, cancellationToken);

        ApplicationGuard.IsTrue(result == RoleAssignmentResult.LastHolder, Errors.LastPlatformAdministratorCannotBeRemoved);

        await cacheManager.ForgetUserRolesAsync(request.Id);

        // Sin evento si no lo tenia: sacar de un grupo a quien no esta falla en el proveedor de identidad.
        if (result == RoleAssignmentResult.NothingToDo)
        {
            return Unit.Value;
        }

        // Se relee despues de escribir: lo que importa es si le queda en algun otro lado, y lo leido antes aun lo tiene.
        var updated = await repository.FindAsync<UserAggregate>(request.Id, cancellationToken);
        var stillHasItElsewhere = updated is not null && updated.HasRoleOutside(Guid.Empty, role);

        await pubsub.PublishAsync([RoleRemovedToUserDomainEvent.Create(aggregate.Id, aggregate.DisplayName, Guid.Empty, role, stillHasItElsewhere)], cancellationToken);

        return Unit.Value;
    }
}
