using CodeDesignPlus.Net.Microservice.Users.Domain.ValueObjects;

namespace CodeDesignPlus.Net.Microservice.Users.Application.User.DataTransferObjects;

/// <summary>
/// A user of the platform: personal data, the residential complexes they belong to with their roles, and their
/// contact and job information.
/// </summary>
public class UserDto : IDtoBase
{
    /// <summary>
    /// The identifier of the user. It is also the identifier of the account in the identity provider.
    /// </summary>
    /// <example>58869df7-18a5-4980-af64-b37d57843240</example>
    public required Guid Id { get; set; }

    /// <summary>
    /// The first name.
    /// </summary>
    /// <example>María Fernanda</example>
    public string FirstName { get; set; } = null!;

    /// <summary>
    /// The last name.
    /// </summary>
    /// <example>Gómez Rojas</example>
    public string LastName { get; set; } = null!;

    /// <summary>
    /// The email address the user signs in with.
    /// </summary>
    /// <example>maria.gomez@gmail.com</example>
    public string Email { get; set; } = null!;

    /// <summary>
    /// The mobile phone number, with the country code.
    /// </summary>
    /// <example>+573001234567</example>
    public string Phone { get; set; } = null!;

    /// <summary>
    /// The name shown on the screens. May be <c>null</c>.
    /// </summary>
    /// <example>María Fernanda Gómez</example>
    public string? DisplayName { get; set; } = null!;

    /// <summary>
    /// The number of the identity document.
    /// </summary>
    /// <example>1023456781</example>
    public string DocumentNumber { get; set; } = null!;

    /// <summary>
    /// The type of the identity document. May be <c>null</c> on older users.
    /// </summary>
    public DocumentType? DocumentType { get; set; }

    /// <summary>
    /// The residential complexes the user belongs to, with the roles the user has in each one.
    /// </summary>
    public List<TenantDto> Tenants { get; set; } = [];

    /// <summary>
    /// The platform roles: the ones that do not depend on a residential complex. The roles in each complex are in
    /// <see cref="TenantDto.Roles"/>.
    /// </summary>
    /// <example>[]</example>
    public string[] Roles { get; set; } = null!;

    /// <summary>
    /// Where the user can be reached.
    /// </summary>
    public ContactInfo Contact { get; set; } = null!;

    /// <summary>
    /// Where the user works and what they do there.
    /// </summary>
    public JobInfo Job { get; set; } = null!;

    /// <summary>
    /// The profile picture. <c>null</c> if the user has none.
    /// </summary>
    public UserPicture? Picture { get; set; } = null!;

    /// <summary>
    /// Whether the user can sign in.
    /// </summary>
    /// <example>true</example>
    public bool IsActive { get; set; }
}
