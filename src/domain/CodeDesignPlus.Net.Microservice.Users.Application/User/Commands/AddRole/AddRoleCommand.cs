namespace CodeDesignPlus.Net.Microservice.Users.Application.User.Commands.AddRole;

/// <summary>
/// Gives a user a role in a residential complex. If the user does not belong to the complex yet, it is added first.
/// </summary>
/// <param name="Id">The identifier of the user who receives the role. <example>58869df7-18a5-4980-af64-b37d57843240</example></param>
/// <param name="TenantId">The residential complex the role applies to. In the other complexes the user keeps the roles they have. <example>5ba0755d-5c05-48c1-baa8-36154eacb74f</example></param>
/// <param name="Role">The identifier of the role in the roles catalog. <example>20000000-0000-0000-0000-000000000001</example></param>
/// <param name="IdUser">The service sets it to the signed-in user, who gives the role: any value sent in the body is replaced. <example>58869df7-18a5-4980-af64-b37d57843240</example></param>
[DtoGenerator]
public record AddRoleCommand(Guid Id, Guid TenantId, Guid Role, Guid IdUser) : ICommand;

public class Validator : AbstractValidator<AddRoleCommand>
{
    public Validator()
    {
        RuleFor(x => x.Id).NotEmpty().NotNull();
        RuleFor(x => x.TenantId).NotEmpty().NotNull();
        RuleFor(x => x.Role).NotEmpty().NotNull();
        RuleFor(x => x.IdUser).NotEmpty().NotNull();
    }
}
