using CodeDesignPlus.Net.Exceptions;

namespace CodeDesignPlus.Net.Microservice.Users.Application;

public class Errors: IErrorCodes
{    
    public static readonly Error UnknownError = new("200");

    public static readonly Error InvalidRequest = new("201");
    public static readonly Error UserAlreadyExists = new("202");
    public static readonly Error UserNotFound = new("203");

    /// <summary>
    /// La copropiedad del rol no se pudo resolver en el directorio.
    /// </summary>
    /// <remarks>
    /// El directorio no distingue «no existe» de «ahora mismo no puedo comprobarlo», asi que este error
    /// cubre los dos. Se reintenta: si el dato era malo acabara en la cola de descartes, donde se ve; si
    /// era una caida pasajera, el siguiente intento lo resuelve.
    /// <para>
    /// <b>No cubre</b> que el usuario todavia no pertenezca a la copropiedad: eso no es un error, es como
    /// se entra en ella, y el manejador lo resuelve anadiendosela.
    /// </para>
    /// </remarks>
    public static readonly Error TenantCouldNotBeResolved = new("204");

    /// <summary>
    /// Ya hay un usuario con ese correo. Quien invita tiene que buscarlo y reutilizar su cuenta (pendings/215).
    /// </summary>
    public static readonly Error UserEmailAlreadyExists = new("205");

    /// <summary>
    /// El correo es de una cuenta que desactivó un administrador: no se reutiliza ni se crea otra con él (la misma regla de
    /// la pantalla al invitar, pendings/744).
    /// </summary>
    public static readonly Error UserEmailBelongsToDeactivatedAccount = new("206");

    /// <summary>
    /// El pedido de buscar o crear un usuario no trae lo que pide el formulario.
    /// </summary>
    public static readonly Error UserCreationRequestIsInvalid = new("207");

    /// <summary>
    /// El rol de administrador de la plataforma solo lo da o lo quita quien ya lo tiene. La API responde 403.
    /// </summary>
    public static readonly Error PlatformAdministratorRoleIsRestricted = new("208");

    /// <summary>
    /// La cuenta de un administrador de la plataforma solo la cambia o la borra otro administrador. La API responde 403.
    /// </summary>
    public static readonly Error PlatformAdministratorAccountIsRestricted = new("209");

    /// <summary>
    /// La plataforma no se queda sin administrador: al ultimo activo no se le quita el rol, ni se borra ni se desactiva.
    /// </summary>
    public static readonly Error LastPlatformAdministratorCannotBeRemoved = new("210");

    /// <summary>
    /// El rol de administrador de la plataforma solo se da a una cuenta activa.
    /// </summary>
    public static readonly Error PlatformAdministratorMustBeActive = new("211");

    /// <summary>
    /// El rol de administrador de la plataforma no se da dentro de un tenant: tiene su propia operacion.
    /// </summary>
    public static readonly Error PlatformAdministratorRoleIsNotGivenInATenant = new("212");
}
