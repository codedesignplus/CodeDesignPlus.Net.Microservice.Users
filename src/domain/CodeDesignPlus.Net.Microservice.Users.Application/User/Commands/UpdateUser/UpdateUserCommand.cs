namespace CodeDesignPlus.Net.Microservice.Users.Application.User.Commands.UpdateUser;

/// <summary>
/// Updates the personal data of a user.
/// </summary>
/// <param name="Id">The identifier of the user. The route sets it: any value sent in the body is replaced. <example>58869df7-18a5-4980-af64-b37d57843240</example></param>
/// <param name="FirstName">The first name. <example>María Fernanda</example></param>
/// <param name="LastName">The last name. <example>Gómez Rojas</example></param>
/// <param name="DisplayName">The name shown on the screens. Optional; without it the screens build one from the first and last name. <example>María Fernanda Gómez</example></param>
/// <param name="Email">The email address the user signs in with. Unique across users. <example>maria.gomez@gmail.com</example></param>
/// <param name="Phone">The mobile phone number, with the country code. <example>+573001234567</example></param>
/// <param name="DocumentNumber">The number of the identity document. For the types that carry a check digit (in Colombia, the NIT), the number and the digit go together as «number-digit». <example>1023456781</example></param>
/// <param name="DocumentType">The type of the identity document, from the document types catalog.</param>
/// <param name="IsActive">Whether the user can sign in. <example>true</example></param>
[DtoGenerator]
public record UpdateUserCommand(Guid Id, string FirstName, string LastName, string? DisplayName, string Email, string Phone, string DocumentNumber, DocumentType DocumentType, bool IsActive) : ICommand;

public class Validator : AbstractValidator<UpdateUserCommand>
{
    public Validator()
    {
        RuleFor(x => x.Id).NotEmpty().NotNull();
        RuleFor(x => x.FirstName).NotEmpty().NotNull();
        RuleFor(x => x.LastName).NotEmpty().NotNull();
        RuleFor(x => x.Email).NotEmpty().NotNull().EmailAddress();
        RuleFor(x => x.Phone).NotEmpty().NotNull();
        RuleFor(x => x.DocumentNumber).NotEmpty().NotNull();
        RuleFor(x => x.DocumentType).NotNull();
        RuleFor(x => x.DocumentType!.Id).NotEmpty().When(x => x.DocumentType is not null);
        RuleFor(x => x.DocumentType!.Value).NotEmpty().When(x => x.DocumentType is not null);
        RuleFor(x => x.DocumentType!.Code).NotEmpty().When(x => x.DocumentType is not null);
    }
}
