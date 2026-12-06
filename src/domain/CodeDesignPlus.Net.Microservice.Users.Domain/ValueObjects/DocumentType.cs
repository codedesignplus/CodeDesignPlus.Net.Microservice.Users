namespace CodeDesignPlus.Net.Microservice.Users.Domain.ValueObjects;

/// <summary>
/// The type of an identity document, as it is in the document types catalog of the country: the identifier of the
/// entry, its name and its code.
/// </summary>
/// <param name="Id">The identifier of the document type in the catalog.</param>
/// <param name="Value">The name of the document type.</param>
/// <param name="Code">The code of the document type.</param>
public record DocumentType(Guid Id, string Value, string Code)
{
    /// <summary>
    /// The identifier of the document type in the catalog.
    /// </summary>
    /// <example>c0d0c000-0000-0000-0000-000000000013</example>
    public Guid Id { get; init; } = Id;

    /// <summary>
    /// The name of the document type, as people know it.
    /// </summary>
    /// <example>Cédula de Ciudadanía</example>
    public string Value { get; init; } = Value;

    /// <summary>
    /// The code of the document type in the official table of the country; in Colombia, the code of the DIAN.
    /// </summary>
    /// <example>13</example>
    public string Code { get; init; } = Code;
}
