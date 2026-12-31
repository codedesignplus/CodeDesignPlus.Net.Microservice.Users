namespace CodeDesignPlus.Net.Microservice.Users.Application.User.Commands.RemovePlatformAdministrator;

/// <summary>
/// Quita a una cuenta el rol de administrador de la plataforma.
/// </summary>
/// <param name="Id">La cuenta. Quien lo quita sale de la sesion.</param>
public record RemovePlatformAdministratorCommand(Guid Id) : ICommand;

public class Validator : AbstractValidator<RemovePlatformAdministratorCommand>
{
    public Validator()
    {
        RuleFor(x => x.Id).NotEmpty();
    }
}
