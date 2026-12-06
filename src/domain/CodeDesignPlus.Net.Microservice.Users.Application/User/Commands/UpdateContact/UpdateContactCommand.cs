namespace CodeDesignPlus.Net.Microservice.Users.Application.User.Commands.UpdateContact;

/// <summary>
/// Updates the contact information of a user.
/// </summary>
/// <param name="Id">The identifier of the user. The route sets it: any value sent in the body is replaced. <example>58869df7-18a5-4980-af64-b37d57843240</example></param>
/// <param name="Address">The street address. <example>Calle 10 # 43A-30, Torre 2, Apto 804</example></param>
/// <param name="City">The city. <example>Medellín</example></param>
/// <param name="State">The department or state. <example>Antioquia</example></param>
/// <param name="Country">The country. <example>Colombia</example></param>
/// <param name="PostalCode">The postal code. <example>050021</example></param>
/// <param name="Phone">The contact phone number, with the country code. <example>+573001234567</example></param>
/// <param name="Email">The contact email addresses. <example>["maria.gomez@gmail.com"]</example></param>
[DtoGenerator]
public record UpdateContactCommand(Guid Id, string Address, string City, string State, string Country, string PostalCode, string Phone, string[] Email) : ICommand;

public class Validator : AbstractValidator<UpdateContactCommand>
{
    public Validator()
    {
        RuleFor(x => x.Id).NotEmpty().NotNull();
    }
}
