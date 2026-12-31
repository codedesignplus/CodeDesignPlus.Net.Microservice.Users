namespace CodeDesignPlus.Net.Microservice.Users.Application.User.Commands.AddPlatformAdministrator;

/// <summary>
/// Da a una cuenta el rol de administrador de la plataforma.
/// </summary>
/// <param name="Id">La cuenta. Quien lo da sale de la sesion.</param>
public record AddPlatformAdministratorCommand(Guid Id) : ICommand;

public class Validator : AbstractValidator<AddPlatformAdministratorCommand>
{
    public Validator()
    {
        RuleFor(x => x.Id).NotEmpty();
    }
}
