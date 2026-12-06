using System;

namespace CodeDesignPlus.Net.Microservice.Users.Application.User.DataTransferObjects;

/// <summary>
/// A residential complex the user belongs to, with the roles the user has in it.
/// </summary>
public class TenantDto: IDtoBase
{
    /// <summary>
    /// The identifier of the residential complex.
    /// </summary>
    /// <example>5ba0755d-5c05-48c1-baa8-36154eacb74f</example>
    public Guid Id { get; set; }

    /// <summary>
    /// The name of the residential complex.
    /// </summary>
    /// <example>Conjunto Residencial Los Almendros</example>
    public string Name { get; set; } = null!;

    /// <summary>
    /// The roles the user has in this residential complex, as identifiers of the roles catalog.
    /// </summary>
    /// <example>["20000000-0000-0000-0000-000000000001"]</example>
    public List<Guid> Roles { get; set; } = [];

    /// <summary>
    /// If the residential complex was deleted, when its data is purged, in UTC. <c>null</c> while it is active.
    /// </summary>
    /// <example>2027-01-04T05:00:00Z</example>
    public Instant? PurgeAfter { get; set; }
}
