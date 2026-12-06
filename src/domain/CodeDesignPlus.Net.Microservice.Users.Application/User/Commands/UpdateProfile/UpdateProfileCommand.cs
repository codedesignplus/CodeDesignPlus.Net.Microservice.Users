using CodeDesignPlus.Net.Microservice.Users.Domain.ValueObjects;

namespace CodeDesignPlus.Net.Microservice.Users.Application.User.Commands.UpdateProfile;

/// <summary>
/// Updates the whole profile of a user: personal data, contact and job.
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
/// <param name="Contact">Where the user can be reached.</param>
/// <param name="Job">Where the user works and what they do there.</param>
[DtoGenerator]
public record UpdateProfileCommand(Guid Id, string FirstName, string LastName, string? DisplayName, string Email, string Phone, string DocumentNumber, DocumentType DocumentType, bool IsActive, ContactInfo Contact, JobInfo Job) : ICommand;

public class Validator : AbstractValidator<UpdateProfileCommand>
{
    public Validator()
    {
        RuleFor(x => x.Id).NotEmpty().NotNull();
        RuleFor(x => x.FirstName).NotEmpty().NotNull();
        RuleFor(x => x.LastName).NotEmpty().NotNull();
        RuleFor(x => x.Email).NotEmpty().NotNull();
        RuleFor(x => x.Phone).NotEmpty().NotNull();
        RuleFor(x => x.DocumentNumber).NotEmpty().NotNull();
        RuleFor(x => x.DocumentType).NotNull();
        RuleFor(x => x.DocumentType!.Id).NotEmpty().When(x => x.DocumentType is not null);
        RuleFor(x => x.DocumentType!.Value).NotEmpty().When(x => x.DocumentType is not null);
        RuleFor(x => x.DocumentType!.Code).NotEmpty().When(x => x.DocumentType is not null);
        RuleFor(x => x.Contact).NotEmpty().NotNull();
        RuleFor(x => x.Job).NotEmpty().NotNull();
    }
}
