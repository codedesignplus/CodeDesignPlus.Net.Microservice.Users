using CodeDesignPlus.Net.Microservice.Users.Domain.DomainEvents;

namespace CodeDesignPlus.Net.Microservice.Users.Application.User.Commands.AddPlatformAdministrator;

/// <summary>
/// Da a una cuenta activa el rol de administrador de la plataforma. Repetirlo no cambia nada.
/// </summary>
/// <remarks>
/// El evento sale aunque ya lo tuviera: entrar en un grupo en el que ya se esta es inofensivo, y asi repetir la operacion
/// recupera el grupo del proveedor de identidad si se quedo atras.
/// </remarks>
/// <param name="repository">El repositorio de usuarios.</param>
/// <param name="rolePolicy">Quien puede dar el rol.</param>
/// <param name="user">La sesion.</param>
/// <param name="options">Los roles que este servicio conoce por configuracion.</param>
/// <param name="pubsub">El bus de eventos.</param>
/// <param name="cacheManager">La cache de usuarios.</param>
public class AddPlatformAdministratorCommandHandler(IUserRepository repository, IPlatformAdministratorRolePolicy rolePolicy, IUserContext user, IOptions<RoleAssignmentOptions> options, IPubSub pubsub, ICacheManager cacheManager) : ICommandHandler<AddPlatformAdministratorCommand>
{
    /// <inheritdoc/>
    public async ValueTask<Unit> Handle(AddPlatformAdministratorCommand request, CancellationToken cancellationToken)
    {
        ApplicationGuard.IsNull(request, Errors.InvalidRequest);

        var role = options.Value.PlatformAdministratorRole;

        await rolePolicy.EnsureCanChangeAsync([role], cancellationToken);

        var aggregate = await repository.FindAsync<UserAggregate>(request.Id, cancellationToken);

        ApplicationGuard.IsNull(aggregate, Errors.UserNotFound);

        var result = await repository.AddPlatformRoleAsync(request.Id, role, user.IdUser, cancellationToken);

        ApplicationGuard.IsTrue(result == RoleAssignmentResult.AccountNotActive, Errors.PlatformAdministratorMustBeActive);

        await cacheManager.ForgetUserRolesAsync(request.Id);

        await pubsub.PublishAsync([RoleAddedToUserDomainEvent.Create(aggregate.Id, aggregate.DisplayName, Guid.Empty, role)], cancellationToken);

        return Unit.Value;
    }
}
