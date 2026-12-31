namespace CodeDesignPlus.Net.Microservice.Users.Application.User.Commands.UpdateUser;

public class UpdateUserCommandHandler(IUserRepository repository, IPlatformAdministratorRolePolicy rolePolicy, IUserContext user, IPubSub pubsub, ICacheManager cacheManager, IOptions<UserDocumentOptions> documentOptions) : ICommandHandler<UpdateUserCommand>
{
    public async ValueTask<Unit> Handle(UpdateUserCommand request, CancellationToken cancellationToken)
    {
        ApplicationGuard.IsNull(request, Errors.InvalidRequest);

        var aggregate = await repository.FindAsync<UserAggregate>(request.Id, cancellationToken);

        ApplicationGuard.IsNull(aggregate, Errors.UserNotFound);

        await rolePolicy.EnsureCanChangeAccountAsync(aggregate, cancellationToken);

        var wasActive = aggregate.IsActive;

        aggregate.Update(request.FirstName, request.LastName, request.Email, request.Phone, request.DisplayName, request.DocumentNumber, request.DocumentType, request.IsActive, user.IdUser, documentOptions.Value.ToRules());

        // Despues de validar los datos: si no fueran validos, la cuenta no debe quedar desactivada.
        if (wasActive && !aggregate.IsActive)
        {
            await rolePolicy.RetireAsync(aggregate, cancellationToken);
        }

        await repository.UpdateAsync(aggregate, cancellationToken);

        await pubsub.PublishAsync(aggregate.GetAndClearEvents(), cancellationToken);

        var exist = await cacheManager.ExistsAsync(request.Id.ToString());

        if (exist)
            await cacheManager.RemoveAsync(request.Id.ToString());

        return Unit.Value;
    }
}