namespace CodeDesignPlus.Net.Microservice.Users.Domain.DomainEvents;

/// <summary>
/// La persona que otro servicio pidió dar de alta ya tiene cuenta: la recién creada y asociada a la copropiedad, o la que
/// ya existía con ese correo.
/// </summary>
/// <remarks>
/// Es la respuesta de éxito a un pedido de alta por mensajes (la puesta en marcha de una copropiedad, pendings/748): quien
/// pidió necesita saber con qué usuario seguir, y si el correo ya tenía cuenta no es el que pidió crear. El alta en sí
/// publica además el <see cref="UserRegisteredDomainEvent"/> de siempre. El identificador del agregado es el del usuario
/// que quedó.
/// </remarks>
[EventKey<UserAggregate>(1, "UserCreationRequestCompletedDomainEvent")]
public class UserCreationRequestCompletedDomainEvent(
    Guid aggregateId,
    Guid requestId,
    Guid requestedUserId,
    string firstName,
    string lastName,
    string email,
    bool reused,
    Guid tenant,
    Guid? eventId = null,
    Instant? occurredAt = null,
    Dictionary<string, object>? metadata = null
) : DomainEvent(aggregateId, eventId, occurredAt, metadata), ITenant
{
    /// <summary>
    /// El pedido que se contesta, como lo identificó quien lo hizo.
    /// </summary>
    public Guid RequestId { get; } = requestId;

    /// <summary>
    /// El identificador con que se pidió crear el usuario.
    /// </summary>
    public Guid RequestedUserId { get; } = requestedUserId;

    /// <summary>
    /// Los nombres del usuario que quedó.
    /// </summary>
    public string FirstName { get; } = firstName;

    /// <summary>
    /// Los apellidos del usuario que quedó.
    /// </summary>
    public string LastName { get; } = lastName;

    /// <summary>
    /// El correo.
    /// </summary>
    public string Email { get; } = email;

    /// <summary>
    /// Si ya había una cuenta con ese correo y se usó esa en vez de crear otra.
    /// </summary>
    public bool Reused { get; } = reused;

    /// <summary>
    /// La copropiedad del pedido.
    /// </summary>
    public Guid Tenant { get; } = tenant;

    /// <summary>
    /// Crea la respuesta de éxito.
    /// </summary>
    /// <param name="user">El usuario que quedó.</param>
    /// <param name="requestId">El pedido.</param>
    /// <param name="requestedUserId">El identificador con que se pidió crearlo.</param>
    /// <param name="tenant">La copropiedad del pedido.</param>
    /// <returns>El evento.</returns>
    public static UserCreationRequestCompletedDomainEvent Create(UserAggregate user, Guid requestId, Guid requestedUserId, Guid tenant) =>
        new(user.Id, requestId, requestedUserId, user.FirstName, user.LastName, user.Email, user.Id != requestedUserId, tenant);
}
