using CodeDesignPlus.Net.Microservice.Users.Domain.Entities;

namespace CodeDesignPlus.Net.Microservice.Users.Domain.Repositories;

public interface IUserRepository : IRepositoryBase
{
    /// <summary>
    /// Desactiva una cuenta que tiene un rol de plataforma, salvo que no quede otra activa con ese rol.
    /// </summary>
    /// <remarks>
    /// Primero escribe y despues vuelve a contar: si dos cuentas se retiran a la vez, la que escribe de segunda ya ve
    /// desactivada a la primera y se deshace. Contar solo antes dejaria pasar a las dos. En el peor caso se rechazan ambas.
    /// </remarks>
    /// <param name="id">La cuenta que se desactiva.</param>
    /// <param name="role">El id del rol de plataforma en el catalogo.</param>
    /// <param name="cancellationToken">Token de cancelacion.</param>
    /// <returns><c>true</c> si quedo desactivada; <c>false</c> si es la ultima y sigue activa.</returns>
    Task<bool> DeactivateUnlessLastAsync(Guid id, Guid role, CancellationToken cancellationToken);

    /// <summary>
    /// Da un rol de plataforma a una cuenta activa, sin reescribir el documento entero.
    /// </summary>
    /// <remarks>
    /// Si ya lo tenia no se escribe nada: <c>UpdatedBy</c> y <c>UpdatedAt</c> siguen diciendo quien se lo dio.
    /// </remarks>
    /// <param name="id">La cuenta.</param>
    /// <param name="role">El id del rol de plataforma en el catalogo.</param>
    /// <param name="updatedBy">Quien lo da.</param>
    /// <param name="cancellationToken">Token de cancelacion.</param>
    /// <returns><c>Applied</c>, <c>NothingToDo</c> si ya lo tenia o <c>AccountNotActive</c>.</returns>
    Task<RoleAssignmentResult> AddPlatformRoleAsync(Guid id, Guid role, Guid updatedBy, CancellationToken cancellationToken);

    /// <summary>
    /// Quita un rol de plataforma a una cuenta, salvo que sea la unica activa que lo tiene.
    /// </summary>
    /// <remarks>
    /// Escribe y despues vuelve a contar, como <see cref="DeactivateUnlessLastAsync"/> y con la misma cuenta: vale tambien
    /// si a la vez se desactiva o se borra otra. A una cuenta inactiva se le quita siempre, porque no cuenta.
    /// </remarks>
    /// <param name="id">La cuenta.</param>
    /// <param name="role">El id del rol de plataforma en el catalogo.</param>
    /// <param name="updatedBy">Quien lo quita.</param>
    /// <param name="cancellationToken">Token de cancelacion.</param>
    /// <returns><c>Applied</c>, <c>NothingToDo</c> si no lo tenia o <c>LastHolder</c>.</returns>
    Task<RoleAssignmentResult> RemovePlatformRoleUnlessLastAsync(Guid id, Guid role, Guid updatedBy, CancellationToken cancellationToken);

    /// <summary>
    /// Anade un rol al usuario en una copropiedad, sin reescribir el documento entero.
    /// </summary>
    /// <remarks>
    /// El rol y la copropiedad los asignan procesos distintos que pueden coincidir en el tiempo: al registrar
    /// una titularidad y su residente, dos consumidores llaman a la vez. Leer el usuario, anadirle un rol y
    /// guardarlo entero hace que el ultimo en escribir borre lo del otro — <b>y ocurrio</b>: el 2026-08-19 un
    /// propietario se quedo sin su rol de residente porque los dos se crearon con 59 ms de diferencia.
    /// <para>
    /// Con <c>$addToSet</c> sobre el operador posicional la base anade dentro de la copropiedad que casa con
    /// el filtro, sobre el estado real y no sobre el que se leyo. Ademas no duplica, asi que repetir la
    /// operacion es inofensivo.
    /// </para>
    /// <para>
    /// La pertenencia se comprueba en el mismo filtro y no antes con una lectura: comprobarla aparte dejaria
    /// una ventana entre la comprobacion y la escritura.
    /// </para>
    /// </remarks>
    Task<RoleAssignmentResult> AddRoleAsync(Guid id, Guid tenantId, Guid role, Guid updatedBy, CancellationToken cancellationToken);

    /// <summary>
    /// Retira un rol del usuario en una copropiedad, sin reescribir el documento entero.
    /// </summary>
    /// <remarks>
    /// Misma razon que <see cref="AddRoleAsync"/>. Y retirarlo de una copropiedad no lo retira de las demas:
    /// quien consuma el evento tiene que comprobar que no le queda en ninguna otra antes de sacar al usuario
    /// del grupo del proveedor de identidad, que si es global.
    /// </remarks>
    Task<RoleAssignmentResult> RemoveRoleAsync(Guid id, Guid tenantId, Guid role, Guid updatedBy, CancellationToken cancellationToken);

    /// <summary>
    /// Anade una copropiedad al usuario sin reescribir el documento entero.
    /// </summary>
    /// <remarks>
    /// Misma razon que <see cref="AddRoleAsync"/>: un administrador que compra su segunda copropiedad tiene
    /// las dos escrituras compitiendo por el mismo documento.
    /// </remarks>
    /// <returns><c>true</c> si la copropiedad no estaba y se anadio.</returns>
    Task<bool> AddTenantAsync(Guid id, TenantEntity tenant, Guid updatedBy, CancellationToken cancellationToken);

    /// <summary>
    /// Los usuarios que pertenecen a una copropiedad, incluidos los dados de baja.
    /// </summary>
    /// <remarks>
    /// Se incluyen los dados de baja porque tambien guardan la membresia: al purgar la copropiedad no debe quedar
    /// ningun documento que la nombre.
    /// </remarks>
    Task<List<UserAggregate>> FindByTenantAsync(Guid tenantId, CancellationToken cancellationToken);

    /// <summary>
    /// Quita una copropiedad al usuario, con sus roles, sin reescribir el documento entero.
    /// </summary>
    /// <remarks>
    /// Misma razon que <see cref="AddRoleAsync"/>: un <c>$pull</c> sobre el estado real, que no pisa lo que otro
    /// proceso haya escrito en las demas copropiedades del usuario. Repetirlo es inofensivo.
    /// </remarks>
    /// <returns><c>true</c> si el usuario pertenecia a la copropiedad y se le quito.</returns>
    Task<bool> RemoveTenantAsync(Guid id, Guid tenantId, CancellationToken cancellationToken);

    /// <summary>
    /// Vuelve a activar la cuenta que el sistema desactivó porque al usuario no le quedaba nada, sin reescribir el documento.
    /// </summary>
    /// <remarks>
    /// Misma razón que <see cref="AddRoleAsync"/>: se llama justo después de asignar un rol y no debe pisar lo que otro
    /// proceso escriba a la vez. Una cuenta activa, o desactivada por una persona, no se toca. Repetirlo es inofensivo.
    /// </remarks>
    /// <param name="id">El usuario.</param>
    /// <param name="updatedBy">Quien asigna el rol que la reactiva.</param>
    /// <param name="cancellationToken">Token de cancelación.</param>
    /// <returns><c>true</c> si la cuenta estaba desactivada por eso y se reactivó.</returns>
    Task<bool> ReactivateReleasedAsync(Guid id, Guid updatedBy, CancellationToken cancellationToken);

    /// <summary>
    /// Marca la copropiedad del usuario como eliminada, con su fecha de purga, o le quita la marca si se restauró.
    /// </summary>
    /// <remarks>
    /// Misma razón que <see cref="AddRoleAsync"/>: se escribe solo ese campo de esa copropiedad, sin reescribir el
    /// documento. Repetirlo es inofensivo.
    /// </remarks>
    /// <param name="id">El usuario.</param>
    /// <param name="tenantId">La copropiedad.</param>
    /// <param name="purgeAfter">La fecha de purga, o <c>null</c> si la copropiedad se restauró.</param>
    /// <param name="cancellationToken">Token de cancelación.</param>
    /// <returns><c>true</c> si el usuario pertenece a la copropiedad.</returns>
    Task<bool> SetTenantPurgeAfterAsync(Guid id, Guid tenantId, Instant? purgeAfter, CancellationToken cancellationToken);

    /// <summary>
    /// Si ya hay un usuario con ese correo, sin distinguir mayúsculas ni espacios alrededor (pendings/215).
    /// </summary>
    /// <remarks>
    /// La unicidad del correo es una invariante del caso de uso de crear, no de la base: no hay índice único, por
    /// decisión del usuario.
    /// </remarks>
    Task<bool> ExistsByEmailAsync(string email, CancellationToken cancellationToken);

    /// <summary>
    /// El usuario con ese correo, sin distinguir mayúsculas ni espacios alrededor, o nulo si no hay (pendings/748).
    /// </summary>
    /// <remarks>
    /// Es la búsqueda por correo de la pantalla al invitar a alguien: un correo que ya tiene cuenta reutiliza esa cuenta en
    /// vez de crear otra (pendings/215).
    /// </remarks>
    /// <param name="email">El correo.</param>
    /// <param name="cancellationToken">Token de cancelación.</param>
    /// <returns>El usuario, o nulo.</returns>
    Task<UserAggregate?> FindByEmailAsync(string email, CancellationToken cancellationToken);

    /// <summary>
    /// Una pagina de los usuarios vivos para la foto que pide una copia al arrancar, en orden estable por id.
    /// </summary>
    /// <remarks>
    /// Los dados de baja no entran: una foto es de agregados vivos.
    /// </remarks>
    /// <param name="tenant">Solo los miembros de esa copropiedad, o <c>null</c> para todos.</param>
    /// <param name="page">La pagina, empezando en 1.</param>
    /// <param name="pageSize">Cuantos usuarios por pagina.</param>
    /// <param name="cancellationToken">Token de cancelación.</param>
    Task<List<UserAggregate>> GetSnapshotPageAsync(Guid? tenant, int page, int pageSize, CancellationToken cancellationToken);

    /// <summary>
    /// Guarda el registro nuevo si su id no existe todavía (pendings/589, regla 66).
    /// </summary>
    /// <param name="user">El agregado nuevo.</param>
    /// <param name="cancellationToken">Token de cancelación.</param>
    /// <returns><c>false</c> si otro envío del mismo formulario ya lo guardó: el segundo choca contra la clave primaria.</returns>
    Task<bool> CreateIfAbsentAsync(UserAggregate user, CancellationToken cancellationToken);
}
