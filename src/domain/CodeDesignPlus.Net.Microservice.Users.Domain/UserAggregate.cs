using CodeDesignPlus.Net.Core.Abstractions.Options;
using CodeDesignPlus.Net.Microservice.Users.Domain.Entities;
using CodeDesignPlus.Net.Microservice.Users.Domain.ValueObjects;

namespace CodeDesignPlus.Net.Microservice.Users.Domain;

public class UserAggregate(Guid id) : AggregateRootBase(id)
{
    public UserPicture? Picture { get; private set; } = null!;
    public string FirstName { get; private set; } = null!;
    public string LastName { get; private set; } = null!;
    public string Email { get; private set; } = null!;
    public string Phone { get; private set; } = null!;
    public string? DisplayName { get; private set; } = null!;
    public string DocumentNumber { get; private set; } = null!;
    /// <summary>
    /// El tipo de documento del catalogo de ms-catalogs. Obligatorio al crear y al actualizar (pendings/663): la
    /// factura electronica lleva el tipo y el numero del adquiriente y la DIAN no admite uno por defecto. Sigue
    /// siendo anulable en la propiedad porque hay usuarios guardados sin el; lo completan desde su perfil.
    /// </summary>
    public DocumentType? DocumentType { get; private set; }
    public List<TenantEntity> Tenants { get; private set; } = [];

    /// <summary>
    /// Los roles de plataforma: los unicos que no cuelgan de ninguna copropiedad.
    /// </summary>
    /// <remarks>
    /// Los roles de copropiedad viven en <see cref="TenantEntity.Roles"/>. Aqui solo queda lo que se es
    /// en Kappali entera, como quien administra la plataforma: un papel que no depende de que
    /// copropiedad se este mirando.
    /// </remarks>
    public string[] Roles { get; private set; } =  [];
    public ContactInfo Contact { get; private set; } = null!;
    public JobInfo Job { get; private set; } = null!;

    /// <summary>
    /// Cuándo se desactivó la cuenta porque al usuario no le quedó nada: ninguna copropiedad ni rol de plataforma.
    /// </summary>
    /// <remarks>
    /// Nulo si la cuenta está activa o si la desactivó una persona. Distingue las dos desactivaciones: la que hizo el
    /// sistema al retirar el último rol se deshace sola cuando el usuario recibe un rol de nuevo, y solo esa se puede borrar
    /// después con <c>DeleteReleasedUser</c>; la que decidió un administrador no la deshace nadie más que él.
    /// <para>
    /// Miembro suelto y no argumento del constructor: los usuarios guardados no lo traen (regla 31).
    /// </para>
    /// </remarks>
    public Instant? ReleasedAt { get; private set; }

    public UserAggregate(Guid id, string firstName, string lastName, string email, string phone, string? displayName, string documentNumber, DocumentType documentType, bool isActive, DocumentCheckDigitRules documentRules) : this(id)
    {
        DomainGuard.GuidIsEmpty(id, Errors.IdUserIsRequired);
        DomainGuard.IsNullOrEmpty(firstName, Errors.FirstNameRequired);
        DomainGuard.IsNullOrEmpty(lastName, Errors.LastNameRequired);
        DomainGuard.IsNullOrEmpty(email, Errors.EmailRequired);
        DomainGuard.IsNullOrEmpty(phone, Errors.PhoneRequired);
        DomainGuard.IsNullOrEmpty(documentNumber, Errors.DocumentNumberRequired);
        DomainGuard.IsNull(documentType, Errors.DocumentTypeRequired);
        DomainGuard.IsNullOrWhiteSpace(documentType.Code, Errors.DocumentTypeRequired);
        DomainGuard.IsNull(documentRules, Errors.DocumentRulesRequired);
        documentRules.Ensure(documentType.Code, documentNumber);

        FirstName = firstName;
        LastName = lastName;
        Email = email;
        Phone = phone;
        DisplayName = displayName ?? $"{firstName} {lastName}";
        DocumentNumber = documentNumber;
        DocumentType = documentType;

        CreatedAt = SystemClock.Instance.GetCurrentInstant();
        IsActive = isActive;

        this.AddEvent(UserRegisteredDomainEvent.Create(Id, FirstName, LastName, Email, Phone, DisplayName, DocumentNumber, DocumentType, IsActive));
    }

    public static UserAggregate Create(Guid id, string firstName, string lastName, string email, string phone, string? displayName, string documentNumber, DocumentType documentType, bool isActive, DocumentCheckDigitRules documentRules)
    {
        return new UserAggregate(id, firstName, lastName, email, phone, displayName, documentNumber, documentType, isActive, documentRules);
    }

    public void Update(string firstName, string lastName, string email, string phone, string? displayName, string documentNumber, DocumentType documentType, bool isActive, Guid updatedBy, DocumentCheckDigitRules documentRules)
    {
        DomainGuard.IsNullOrEmpty(firstName, Errors.FirstNameRequired);
        DomainGuard.IsNullOrEmpty(lastName, Errors.LastNameRequired);
        DomainGuard.IsNullOrEmpty(email, Errors.EmailRequired);
        DomainGuard.IsNullOrEmpty(phone, Errors.PhoneRequired);
        DomainGuard.IsNullOrEmpty(documentNumber, Errors.DocumentNumberRequired);
        DomainGuard.IsNull(documentType, Errors.DocumentTypeRequired);
        DomainGuard.IsNullOrWhiteSpace(documentType.Code, Errors.DocumentTypeRequired);
        DomainGuard.IsNull(documentRules, Errors.DocumentRulesRequired);
        documentRules.Ensure(documentType.Code, documentNumber);
        DomainGuard.GuidIsEmpty(updatedBy, Errors.UpdateByInvalid);

        FirstName = firstName;
        LastName = lastName;
        Email = email;
        Phone = phone;
        DisplayName = displayName;
        DocumentNumber = documentNumber;
        DocumentType = documentType;
        ReleasedAt = isActive == IsActive ? ReleasedAt : null;
        IsActive = isActive;
        Picture = Picture;
        UpdatedBy = updatedBy;
        UpdatedAt = SystemClock.Instance.GetCurrentInstant();

        this.AddEvent(UserUpdatedDomainEvent.Create(Id, FirstName, LastName, Email, Phone, DisplayName, DocumentNumber, DocumentType, IsActive));
    }

    public void UpdatePicture(Guid id, string name, string target, Guid updatedBy)
    {
        DomainGuard.GuidIsEmpty(id, Errors.IdUserIsRequired);
        DomainGuard.IsNullOrEmpty(name, Errors.ImageRequired);
        DomainGuard.IsNullOrEmpty(target, Errors.ImageRequired);
        DomainGuard.GuidIsEmpty(updatedBy, Errors.UpdateByInvalid);
        
        var previous = Picture?.Id;

        Picture = UserPicture.Create(id, name, target);

        UpdatedBy = updatedBy;
        UpdatedAt = SystemClock.Instance.GetCurrentInstant();

        this.AddEvent(UserPictureUpdatedDomainEvent.Create(Id, Picture.Name, Picture.Target));

        if (previous is { } old && old != id)
            ReleasePicture(old, updatedBy);
    }

    public void AddTenant(Guid tenantId, string name, Guid updateBy)
    {
        DomainGuard.GuidIsEmpty(tenantId, Errors.IdUserIsRequired);
        DomainGuard.IsNullOrEmpty(name, Errors.FirstNameRequired);
        DomainGuard.IsTrue(Tenants.Any(t => t.Id == tenantId), Errors.TenantAlreadyExists);
        DomainGuard.GuidIsEmpty(updateBy, Errors.UpdateByInvalid);

        var tenant = new TenantEntity
        {
            Id = tenantId,
            Name = name
        };

        Tenants.Add(tenant);

        UpdatedBy = updateBy;
        UpdatedAt = SystemClock.Instance.GetCurrentInstant();

        this.AddEvent(TenantAddedDomainEvent.Create(Id, DisplayName, Email, tenant));
    }
    public void RemoveTenant(Guid tenantId, Guid updateBy)
    {
        DomainGuard.GuidIsEmpty(tenantId, Errors.IdUserIsRequired);

        var tenant = Tenants.FirstOrDefault(t => t.Id == tenantId);

        DomainGuard.IsNull(tenant, Errors.TenantNotFound);

        Tenants.Remove(tenant);
        UpdatedBy = updateBy;
        UpdatedAt = SystemClock.Instance.GetCurrentInstant();

        this.AddEvent(TenantRemovedDomainEvent.Create(Id, DisplayName, tenant));
    }
    /// <summary>
    /// Anade un rol al usuario en una copropiedad concreta.
    /// </summary>
    /// <remarks>
    /// <b>Un rol sin copropiedad no existe.</b> El guard de pertenencia es la mitad del arreglo: hasta
    /// ahora no habia con que comprobar si el usuario pertenecia a la copropiedad en la que se le estaba
    /// dando un papel, porque la copropiedad no se pedia.
    /// </remarks>
    /// <param name="tenantId">La copropiedad en la que tendra el rol.</param>
    /// <param name="role">El id del rol en el catalogo, que es el mismo en todos los entornos.</param>
    /// <param name="updatedBy">Quien lo asigna.</param>
    public void AddRole(Guid tenantId, Guid role, Guid updatedBy)
    {
        DomainGuard.GuidIsEmpty(role, Errors.RolesRequired);
        DomainGuard.GuidIsEmpty(updatedBy, Errors.UpdateByInvalid);

        var tenant = Tenants.FirstOrDefault(t => t.Id == tenantId);

        DomainGuard.IsNull(tenant, Errors.TenantNotFound);
        DomainGuard.IsTrue(tenant.Roles.Contains(role), Errors.RoleAlreadyExists);

        tenant.Roles.Add(role);
        UpdatedBy = updatedBy;
        UpdatedAt = SystemClock.Instance.GetCurrentInstant();

        this.AddEvent(RoleAddedToUserDomainEvent.Create(Id, DisplayName, tenantId, role));
    }
    /// <summary>
    /// Retira un rol del usuario en una copropiedad concreta.
    /// </summary>
    /// <remarks>
    /// Retirarlo de una no lo retira de las demas. Quien lo consuma tiene que tenerlo presente antes de
    /// sacar al usuario del grupo del proveedor de identidad, que si es global.
    /// </remarks>
    /// <param name="tenantId">La copropiedad de la que se retira.</param>
    /// <param name="role">El id del rol en el catalogo, que es el mismo en todos los entornos.</param>
    /// <param name="updateBy">Quien lo retira.</param>
    public void RemoveRole(Guid tenantId, Guid role, Guid updateBy)
    {
        DomainGuard.GuidIsEmpty(role, Errors.RolesRequired);

        var tenant = Tenants.FirstOrDefault(t => t.Id == tenantId);

        DomainGuard.IsNull(tenant, Errors.TenantNotFound);
        DomainGuard.IsFalse(tenant.Roles.Contains(role), Errors.RoleNotFound);

        tenant.Roles.Remove(role);

        UpdatedBy = updateBy;
        UpdatedAt = SystemClock.Instance.GetCurrentInstant();

        var leQuedaEnOtra = HasRoleOutside(tenantId, role);

        this.AddEvent(RoleRemovedToUserDomainEvent.Create(Id, DisplayName, tenantId, role, leQuedaEnOtra));
    }

    /// <summary>
    /// Si el usuario tiene un rol fuera de una copropiedad: en otra, o como rol de plataforma.
    /// </summary>
    /// <remarks>
    /// Es lo que decide si sigue en el grupo del proveedor de identidad, que es global.
    /// </remarks>
    /// <param name="tenantId">La copropiedad que no cuenta, o <see cref="Guid.Empty"/> para contarlas todas.</param>
    /// <param name="role">El id del rol en el catalogo.</param>
    /// <returns><c>true</c> si le queda en algun otro lado.</returns>
    public bool HasRoleOutside(Guid tenantId, Guid role)
    {
        return Tenants.Exists(x => x.Id != tenantId && x.Roles.Contains(role))
            || Roles.Any(x => Guid.TryParse(x, out var value) && value == role);
    }

    /// <summary>
    /// Retira al usuario de una copropiedad que se purgo, con todos los roles que tenia en ella.
    /// </summary>
    /// <remarks>
    /// A diferencia de <see cref="RemoveTenant"/>, emite un <see cref="RoleRemovedToUserDomainEvent"/> por cada
    /// rol: la copropiedad ya no existe, y sin esos eventos ms-microsoftgraph dejaria al usuario en los grupos
    /// del proveedor de identidad. Cada uno lleva si le queda ese rol en otra copropiedad, que es lo que decide
    /// si se le saca del grupo, que es global.
    /// </remarks>
    /// <param name="tenantId">La copropiedad purgada.</param>
    public void RemovePurgedTenant(Guid tenantId)
    {
        var tenant = Tenants.FirstOrDefault(t => t.Id == tenantId);

        DomainGuard.IsNull(tenant, Errors.TenantNotFound);

        Tenants.Remove(tenant);

        UpdatedAt = SystemClock.Instance.GetCurrentInstant();

        foreach (var role in tenant.Roles)
        {
            var stillHasItElsewhere = HasRoleOutside(tenantId, role);

            this.AddEvent(RoleRemovedToUserDomainEvent.Create(Id, DisplayName, tenantId, role, stillHasItElsewhere));
        }

        this.AddEvent(TenantRemovedDomainEvent.Create(Id, DisplayName, tenant));
    }

    /// <summary>
    /// Desactiva la cuenta del usuario al que no le queda nada, en vez de borrarla.
    /// </summary>
    /// <remarks>
    /// Lo pide quien retira el último rol con <c>KeepAccount</c>: la cuenta deja de poder entrar (ms-microsoftgraph la
    /// deshabilita en el proveedor de identidad), pero sigue existiendo para que se le pueda devolver un rol o borrar más
    /// tarde con <c>DeleteReleasedUser</c>.
    /// </remarks>
    /// <param name="updatedBy">Quien lo pide.</param>
    public void Release(Guid updatedBy)
    {
        DomainGuard.GuidIsEmpty(updatedBy, Errors.UpdateByInvalid);

        IsActive = false;
        ReleasedAt = SystemClock.Instance.GetCurrentInstant();
        UpdatedBy = updatedBy;
        UpdatedAt = ReleasedAt;

        this.AddEvent(UserDeactivatedDomainEvent.Create(Id, DisplayName));
    }

    /// <summary>
    /// Si la cuenta está desactivada porque al usuario no le quedó nada, y sigue sin nada.
    /// </summary>
    /// <returns><c>true</c> si se puede borrar con <c>DeleteReleasedUser</c>.</returns>
    public bool IsReleasedAndUnused()
    {
        return !IsActive && ReleasedAt is not null && Tenants.Count == 0 && Roles.Length == 0;
    }

    public void Delete(Guid deletedBy)
    {
        DomainGuard.GuidIsEmpty(deletedBy, Errors.IdUserIsRequired);

        this.IsDeleted = true;
        this.IsActive = false;
        this.DeletedAt = SystemClock.Instance.GetCurrentInstant();
        this.DeletedBy = deletedBy;

        this.AddEvent(UserDeletedDomainEvent.Create(Id, FirstName, LastName, Email, Phone, DisplayName, DocumentNumber, DocumentType, IsActive));

        if (Picture is not null)
            ReleasePicture(Picture.Id, deletedBy);
    }

    /// <summary>
    /// Avisa a ms-filestorage de la foto que el usuario ya no usa, para que la desactive (pendings/172). La foto es de
    /// la plataforma, no de una copropiedad, y por eso se suelta en <see cref="Guid.Empty"/> (pendings/168).
    /// </summary>
    private void ReleasePicture(Guid picture, Guid releasedBy)
    {
        this.AddEvent(FilesReleasedDomainEvent.Create(Id, [picture], releasedBy, Guid.Empty));
    }

    public void UpdateContactInfo(string address, string city, string state, string country, string postalCode, string phone, string[] email, Guid updatedBy)
    {
        Contact = ContactInfo.Create(address, city, state, country, postalCode, phone, email);

        UpdatedBy = updatedBy;
        UpdatedAt = SystemClock.Instance.GetCurrentInstant();

        this.AddEvent(ContactInfoUpdatedDomainEvent.Create(Id, Contact));
    }

    public void UpdateJobInfo(string jobTitle, string companyName, string department, string employeeId, string employeeType, Instant employHireDate, string officeLocation, Guid updatedBy)
    {
        Job = JobInfo.Create(jobTitle, companyName, department, employeeId, employeeType, employHireDate, officeLocation);

        UpdatedBy = updatedBy;
        UpdatedAt = SystemClock.Instance.GetCurrentInstant();

        this.AddEvent(JobInfoUpdatedDomainEvent.Create(Id, Job));
    }

    public void UpdateProfile(string firstName, string lastName, string email, string phone, string? displayName, string documentNumber, DocumentType documentType, bool isActive, ContactInfo contact, JobInfo job, Guid updatedBy, DocumentCheckDigitRules documentRules)
    {
        DomainGuard.IsNullOrEmpty(firstName, Errors.FirstNameRequired);
        DomainGuard.IsNullOrEmpty(lastName, Errors.LastNameRequired);
        DomainGuard.IsNullOrEmpty(email, Errors.EmailRequired);
        DomainGuard.IsNullOrEmpty(phone, Errors.PhoneRequired);
        DomainGuard.IsNullOrEmpty(documentNumber, Errors.DocumentNumberRequired);
        DomainGuard.IsNull(documentType, Errors.DocumentTypeRequired);
        DomainGuard.IsNullOrWhiteSpace(documentType.Code, Errors.DocumentTypeRequired);
        DomainGuard.IsNull(documentRules, Errors.DocumentRulesRequired);
        documentRules.Ensure(documentType.Code, documentNumber);
        DomainGuard.GuidIsEmpty(updatedBy, Errors.UpdateByInvalid);

        FirstName = firstName;
        LastName = lastName;
        Email = email;
        Phone = phone;
        DisplayName = displayName;
        DocumentNumber = documentNumber;
        DocumentType = documentType;
        ReleasedAt = isActive == IsActive ? ReleasedAt : null;
        IsActive = isActive;
        Contact = contact;
        Job = job;
        UpdatedBy = updatedBy;
        UpdatedAt = SystemClock.Instance.GetCurrentInstant();

        this.AddEvent(ProfileUpdatedDomainEvent.Create(Id, FirstName, LastName, Email, Phone, DisplayName, DocumentNumber, DocumentType, IsActive, Contact, Job));
    }

    /// <summary>
    /// La foto del usuario para la copia que la pida al arrancar; no cambia el agregado ni se encola como evento.
    /// </summary>
    /// <returns>La foto, con <see cref="Guid.Empty"/> como tenant porque el usuario es de la plataforma.</returns>
    public UserSnapshotDomainEvent TakeSnapshot()
    {
        return new UserSnapshotDomainEvent(Id, Guid.Empty, FirstName, LastName, Email, Phone, DisplayName, DocumentNumber, DocumentType, IsActive, Contact);
    }
}
