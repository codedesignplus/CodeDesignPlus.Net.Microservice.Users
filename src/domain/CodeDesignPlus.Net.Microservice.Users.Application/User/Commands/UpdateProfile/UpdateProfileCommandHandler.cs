namespace CodeDesignPlus.Net.Microservice.Users.Application.User.Commands.UpdateProfile;

public class UpdateProfileCommandHandler(IUserRepository repository, IPlatformAdministratorRolePolicy rolePolicy, IUserContext user, IPubSub pubsub, ICacheManager cacheManager, IOptions<UserDocumentOptions> documentOptions) : ICommandHandler<UpdateProfileCommand>
{
    public async ValueTask<Unit> Handle(UpdateProfileCommand request, CancellationToken cancellationToken)
    {
        
        ApplicationGuard.IsNull(request, Errors.InvalidRequest);

        var aggregate = await repository.FindAsync<UserAggregate>(request.Id, cancellationToken);

        ApplicationGuard.IsNull(aggregate, Errors.UserNotFound);

        await rolePolicy.EnsureCanChangeAccountAsync(aggregate, cancellationToken);

        var wasActive = aggregate.IsActive;

        aggregate.UpdateProfile(request.FirstName, request.LastName, request.Email, request.Phone, request.DisplayName, request.DocumentNumber, request.DocumentType, request.IsActive, request.Contact, request.Job, user.IdUser, documentOptions.Value.ToRules());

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