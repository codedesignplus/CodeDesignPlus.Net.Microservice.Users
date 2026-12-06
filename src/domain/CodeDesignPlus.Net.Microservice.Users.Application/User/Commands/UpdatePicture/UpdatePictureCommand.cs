namespace CodeDesignPlus.Net.Microservice.Users.Application.User.Commands.UpdatePicture;

/// <summary>
/// Sets the profile picture of a user, a file already uploaded to the file storage service.
/// </summary>
/// <param name="UserId">The identifier of the user. The route sets it: any value sent in the body is replaced. <example>58869df7-18a5-4980-af64-b37d57843240</example></param>
/// <param name="FileId">The identifier of the file in the file storage service. <example>7c9e6679-7425-40de-944b-e07fc1f90ae7</example></param>
/// <param name="Name">The name of the file. <example>maria-gomez.jpg</example></param>
/// <param name="Target">The folder of the file storage service that holds the file. <example>users</example></param>
[DtoGenerator]
public record UpdatePictureCommand(Guid UserId, Guid FileId, string Name, string Target) : ICommand;

public class Validator : AbstractValidator<UpdatePictureCommand>
{
    public Validator()
    {
        RuleFor(x => x.UserId).NotEmpty().NotNull();
        RuleFor(x => x.FileId).NotEmpty().NotNull();
        RuleFor(x => x.Name).NotEmpty().NotNull();
        RuleFor(x => x.Target).NotEmpty().NotNull();
    }
}
