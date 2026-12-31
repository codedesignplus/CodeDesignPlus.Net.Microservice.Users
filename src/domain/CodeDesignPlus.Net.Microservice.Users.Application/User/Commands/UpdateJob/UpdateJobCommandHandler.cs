namespace CodeDesignPlus.Net.Microservice.Users.Application.User.Commands.UpdateJob;

public class UpdateJobCommandHandler(IUserRepository repository, IPlatformAdministratorRolePolicy rolePolicy, IUserContext user, IPubSub pubsub, ICacheManager cacheManager) : ICommandHandler<UpdateJobCommand>
{
    public async ValueTask<Unit> Handle(UpdateJobCommand request, CancellationToken cancellationToken)
    {
        ApplicationGuard.IsNull(request, Errors.InvalidRequest);

        var aggregate = await repository.FindAsync<UserAggregate>(request.Id, cancellationToken);

        ApplicationGuard.IsNull(aggregate, Errors.UserNotFound);

        await rolePolicy.EnsureCanChangeAccountAsync(aggregate, cancellationToken);

        aggregate.UpdateJobInfo(request.JobTitle, request.CompanyName, request.Department, request.EmployeeId, request.EmployeeType, request.EmployHireDate, request.OfficeLocation, user.IdUser);

        await repository.UpdateAsync(aggregate, cancellationToken);

        await pubsub.PublishAsync(aggregate.GetAndClearEvents(), cancellationToken);

        var exist = await cacheManager.ExistsAsync(request.Id.ToString());

        if (exist)
            await cacheManager.RemoveAsync(request.Id.ToString());

        return Unit.Value;
    }
}