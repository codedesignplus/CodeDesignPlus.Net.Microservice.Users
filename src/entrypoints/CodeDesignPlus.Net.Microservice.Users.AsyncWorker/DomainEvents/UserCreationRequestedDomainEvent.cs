namespace CodeDesignPlus.Net.Microservice.Users.AsyncWorker.DomainEvents;

/// <summary>
/// La puesta en marcha de una copropiedad (ms-organization) pide dar de alta a una persona y asociarla a la copropiedad,
/// como lo hace la pantalla al invitar a alguien (pendings/748).
/// </summary>
/// <remarks>
/// Copia del evento que publica ms-organization. Trae los mismos campos que <c>CreateUserCommand</c>, con el identificador
/// generado por quien pide; el identificador del agregado es el del pedido (la carga).
/// </remarks>
[EventKey("SetupImportAggregate", 1, "UserCreationRequestedDomainEvent", "ms-organization", "kappali")]
public class UserCreationRequestedDomainEvent(
    Guid aggregateId,
    Guid userId,
    string firstName,
    string lastName,
    string displayName,
    string email,
    string phone,
    string documentNumber,
    DocumentType documentType,
    Guid requestedBy,
    Guid tenant,
    Guid? eventId = null,
    Instant? occurredAt = null,
    Dictionary<string, object>? metadata = null
) : DomainEvent(aggregateId, eventId, occurredAt, metadata), ITenant
{
    /// <summary>
    /// El identificador con que se crea el usuario si no hay una cuenta con ese correo.
    /// </summary>
    public Guid UserId { get; } = userId;

    /// <summary>
    /// Los nombres.
    /// </summary>
    public string FirstName { get; } = firstName;

    /// <summary>
    /// Los apellidos.
    /// </summary>
    public string LastName { get; } = lastName;

    /// <summary>
    /// El nombre que se muestra.
    /// </summary>
    public string DisplayName { get; } = displayName;

    /// <summary>
    /// El correo, único entre los usuarios.
    /// </summary>
    public string Email { get; } = email;

    /// <summary>
    /// El teléfono.
    /// </summary>
    public string Phone { get; } = phone;

    /// <summary>
    /// El número de documento.
    /// </summary>
    public string DocumentNumber { get; } = documentNumber;

    /// <summary>
    /// El tipo de documento del catálogo, con su código.
    /// </summary>
    public DocumentType DocumentType { get; } = documentType;

    /// <summary>
    /// Quien lanzó el pedido.
    /// </summary>
    public Guid RequestedBy { get; } = requestedBy;

    /// <summary>
    /// La copropiedad a la que se asocia la persona.
    /// </summary>
    public Guid Tenant { get; } = tenant;
}
