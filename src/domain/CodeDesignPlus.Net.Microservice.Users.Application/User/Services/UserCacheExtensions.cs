namespace CodeDesignPlus.Net.Microservice.Users.Application.User.Services;

/// <summary>
/// Lo que este servicio guarda en cache de un usuario.
/// </summary>
public static class UserCacheExtensions
{
    /// <summary>
    /// Olvida al usuario y la foto de sus roles que leen los demas servicios con <c>IRoleDirectory</c>.
    /// </summary>
    /// <remarks>
    /// La primera es la que responde <c>GetUserRoles</c>; la segunda, la clave compartida que el directorio mira antes.
    /// La copia en memoria de cada servicio vence sola al minuto: no hay forma de borrarla desde aqui.
    /// </remarks>
    /// <param name="cacheManager">La cache.</param>
    /// <param name="id">El usuario.</param>
    /// <returns>Una tarea que termina al borrar las dos.</returns>
    public static async Task ForgetUserRolesAsync(this ICacheManager cacheManager, Guid id)
    {
        await cacheManager.RemoveAsync(id.ToString());
        await cacheManager.RemoveGlobalAsync(RoleCacheKeys.Snapshot(id));
    }
}
