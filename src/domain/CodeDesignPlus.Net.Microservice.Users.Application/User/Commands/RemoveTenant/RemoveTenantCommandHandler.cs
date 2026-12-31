namespace CodeDesignPlus.Net.Microservice.Users.Application.User.Commands.RemoveTenant;

public class RemoveTenantCommandHandler(IUserRepository repository, IPlatformAdministratorRolePolicy rolePolicy, IUserContext user, IPubSub pubsub, ICacheManager cacheManager) : ICommandHandler<RemoveTenantCommand>
{
    public async ValueTask<Unit> Handle(RemoveTenantCommand request, CancellationToken cancellationToken)
    {
        ApplicationGuard.IsNull(request, Errors.InvalidRequest);

        var aggregate = await repository.FindAsync<UserAggregate>(request.Id, cancellationToken);

        ApplicationGuard.IsNull(aggregate, Errors.UserNotFound);

        await rolePolicy.EnsureCanChangeAccountAsync(aggregate, cancellationToken);

        // Salir de la copropiedad quita todos los roles que se tenian en ella.
        await rolePolicy.EnsureCanChangeAsync(aggregate.Tenants.Find(x => x.Id == request.IdTenant)?.Roles ?? [], cancellationToken);

        aggregate.RemoveTenant(request.IdTenant, user.IdUser);

        await repository.UpdateAsync(aggregate, cancellationToken);

        await pubsub.PublishAsync(aggregate.GetAndClearEvents(), cancellationToken);

        var exist = await cacheManager.ExistsAsync(request.Id.ToString());

        if (exist)
            await cacheManager.RemoveAsync(request.Id.ToString());

        return Unit.Value;
    }
}