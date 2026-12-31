namespace CodeDesignPlus.Net.Microservice.Users.Domain.Repositories;

/// <summary>
/// En que quedo un intento de asignar o retirar un rol.
/// </summary>
/// <remarks>
/// No es un booleano porque no aplicar el cambio no siempre significa lo mismo: que el rol ya
/// estuviera es no tener nada que hacer, y que la copropiedad no sea del usuario es un error de quien
/// llamo. Con un booleano los dos devolvian <c>false</c> y el segundo pasaba desapercibido.
/// </remarks>
public enum RoleAssignmentResult
{
    /// <summary>
    /// El rol no estaba y quedo asignado, o estaba y quedo retirado.
    /// </summary>
    Applied,

    /// <summary>
    /// No habia nada que hacer: el rol ya estaba, o no estaba y se pedia retirarlo.
    /// </summary>
    NothingToDo,

    /// <summary>
    /// El usuario no pertenece a esa copropiedad, asi que no puede tener un rol en ella.
    /// </summary>
    TenantNotFound,

    /// <summary>
    /// La cuenta no existe o no esta activa, y un rol de plataforma solo se da a una activa.
    /// </summary>
    AccountNotActive,

    /// <summary>
    /// Es la unica cuenta activa con ese rol de plataforma, y se queda con el.
    /// </summary>
    LastHolder,
}
