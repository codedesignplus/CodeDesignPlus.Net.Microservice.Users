namespace CodeDesignPlus.Net.Microservice.Users.Domain.DomainEvents;

/// <summary>
/// La persona que otro servicio pidió dar de alta no se creó: la regla que la rechazó viaja con su código y su mensaje en
/// cada idioma del catálogo.
/// </summary>
/// <remarks>
/// Es la respuesta de rechazo a un pedido de alta por mensajes (la puesta en marcha de una copropiedad, pendings/748).
/// Rechazar es la respuesta, no un fallo del mensaje: reintentarlo daría lo mismo. Los mensajes van ya traducidos porque el
/// catálogo de errores es de este servicio. El identificador del agregado es el del usuario pedido.
/// </remarks>
[EventKey<UserAggregate>(1, "UserCreationRequestRejectedDomainEvent")]
public class UserCreationRequestRejectedDomainEvent(
    Guid aggregateId,
    Guid requestId,
    string code,
    Dictionary<string, string> messages,
    Guid tenant,
    Guid? eventId = null,
    Instant? occurredAt = null,
    Dictionary<string, object>? metadata = null
) : DomainEvent(aggregateId, eventId, occurredAt, metadata), ITenant
{
    /// <summary>
    /// El pedido que se contesta.
    /// </summary>
    public Guid RequestId { get; } = requestId;

    /// <summary>
    /// El código del error del catálogo de ms-users.
    /// </summary>
    public string Code { get; } = code;

    /// <summary>
    /// El mensaje del error por idioma (<c>en</c>, <c>es</c>, <c>fr</c>, <c>pt</c>).
    /// </summary>
    public Dictionary<string, string> Messages { get; } = messages;

    /// <summary>
    /// La copropiedad del pedido.
    /// </summary>
    public Guid Tenant { get; } = tenant;

    /// <summary>
    /// Crea la respuesta de rechazo.
    /// </summary>
    /// <param name="requestedUserId">El usuario pedido.</param>
    /// <param name="requestId">El pedido.</param>
    /// <param name="code">El código del error.</param>
    /// <param name="messages">El mensaje por idioma.</param>
    /// <param name="tenant">La copropiedad del pedido.</param>
    /// <returns>El evento.</returns>
    public static UserCreationRequestRejectedDomainEvent Create(Guid requestedUserId, Guid requestId, string code, Dictionary<string, string> messages, Guid tenant) => new(requestedUserId, requestId, code, messages, tenant);
}
