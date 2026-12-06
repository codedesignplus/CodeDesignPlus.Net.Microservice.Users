using Newtonsoft.Json;

namespace CodeDesignPlus.Net.Microservice.Users.Domain.ValueObjects;

/// <summary>
/// The profile picture of the user: a file kept by the file storage service.
/// </summary>
public sealed partial class UserPicture
{
    /// <summary>
    /// The identifier of the file in the file storage service.
    /// </summary>
    /// <example>7c9e6679-7425-40de-944b-e07fc1f90ae7</example>
    public Guid Id { get; private set; }

    /// <summary>
    /// The name of the file.
    /// </summary>
    /// <example>maria-gomez.jpg</example>
    public string Name { get; private set; }

    /// <summary>
    /// The folder of the file storage service that holds the file.
    /// </summary>
    /// <example>users</example>
    public string Target { get; private set; }

    public UserPicture()
    {
        this.Id = Guid.Empty;
        this.Name = null!;
        this.Target = null!;
    }

    [JsonConstructor]
    public UserPicture(Guid id, string name, string target)
    {
        DomainGuard.GuidIsEmpty(id, Errors.IdUserIsRequired);
        DomainGuard.IsNullOrEmpty(name, Errors.UnknownError);
        DomainGuard.IsNullOrEmpty(target, Errors.UnknownError);

        this.Id = id;
        this.Name = name;
        this.Target = target;
    }
    public static UserPicture Create(Guid id, string name, string target)
    {
        return new UserPicture(id, name, target);
    }
}
