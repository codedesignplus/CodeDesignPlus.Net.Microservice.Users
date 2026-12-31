namespace CodeDesignPlus.Net.Microservice.Users.Application.User.Commands.UpdatePicture;

public class UpdatePictureCommandHandler(IUserRepository repository, IPlatformAdministratorRolePolicy rolePolicy, IUserContext user, IPubSub pubsub, ICacheManager cacheManager) : ICommandHandler<UpdatePictureCommand>
{
    public async ValueTask<Unit> Handle(UpdatePictureCommand request, CancellationToken cancellationToken)
    {
        ApplicationGuard.IsNull(request, Errors.InvalidRequest);

        var aggregate = await repository.FindAsync<UserAggregate>(request.UserId, cancellationToken);

        ApplicationGuard.IsNull(aggregate, Errors.UserNotFound);

        await rolePolicy.EnsureCanChangeAccountAsync(aggregate, cancellationToken);

        aggregate.UpdatePicture(request.FileId, request.Name, request.Target, user.IdUser);

        await repository.UpdateAsync(aggregate, cancellationToken);

        await pubsub.PublishAsync(aggregate.GetAndClearEvents(), cancellationToken);

        var exist = await cacheManager.ExistsAsync(request.UserId.ToString());

        if (exist)
            await cacheManager.RemoveAsync(request.UserId.ToString());

        return Unit.Value;
    }
}