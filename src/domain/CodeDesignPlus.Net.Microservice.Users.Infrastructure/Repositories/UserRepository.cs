using CodeDesignPlus.Net.Microservice.Users.Domain.Entities;
using MongoDB.Bson;

namespace CodeDesignPlus.Net.Microservice.Users.Infrastructure.Repositories;

public class UserRepository(IServiceProvider serviceProvider, IOptions<MongoOptions> mongoOptions, ILogger<UserRepository> logger)
    : RepositoryBase(serviceProvider, mongoOptions, logger), IUserRepository
{
    /// <inheritdoc/>
    public async Task<bool> DeactivateUnlessLastAsync(Guid id, Guid role, CancellationToken cancellationToken)
    {
        var account = Builders<UserAggregate>.Filter.Eq(x => x.Id, id);

        var others = OtherActiveHolders(id, role);

        var collection = GetCollection<UserAggregate>();

        // El caso normal del ultimo se rechaza sin haber tocado su cuenta.
        if (!await collection.Find(others).AnyAsync(cancellationToken))
        {
            return false;
        }

        // Desde aqui sin el token de quien llama: una cancelacion a medias dejaria la cuenta desactivada sin comprobar.
        await collection.UpdateOneAsync(account, Builders<UserAggregate>.Update.Set(x => x.IsActive, false), cancellationToken: CancellationToken.None);

        if (await collection.Find(others).AnyAsync(CancellationToken.None))
        {
            return true;
        }

        await collection.UpdateOneAsync(account, Builders<UserAggregate>.Update.Set(x => x.IsActive, true), cancellationToken: CancellationToken.None);

        return false;
    }

    /// <inheritdoc/>
    public async Task<RoleAssignmentResult> AddPlatformRoleAsync(Guid id, Guid role, Guid updatedBy, CancellationToken cancellationToken)
    {
        var account = ActiveAccounts() & Builders<UserAggregate>.Filter.Eq(x => x.Id, id);

        var update = Builders<UserAggregate>.Update
            .AddToSet(x => x.Roles, role.ToString())
            .Set(x => x.UpdatedBy, updatedBy)
            .Set(x => x.UpdatedAt, SystemClock.Instance.GetCurrentInstant());

        var collection = GetCollection<UserAggregate>();

        // Que este activa y que no lo tenga van en el filtro: sin ventana entre comprobar y escribir, y sin cambiar la
        // auditoria de quien ya lo tenia.
        var result = await collection.UpdateOneAsync(account & Builders<UserAggregate>.Filter.Not(HasPlatformRole(role)), update, cancellationToken: cancellationToken);

        if (result.ModifiedCount > 0)
        {
            return RoleAssignmentResult.Applied;
        }

        var alreadyHasIt = await collection.Find(account & HasPlatformRole(role)).AnyAsync(cancellationToken);

        return alreadyHasIt ? RoleAssignmentResult.NothingToDo : RoleAssignmentResult.AccountNotActive;
    }

    /// <inheritdoc/>
    public async Task<RoleAssignmentResult> RemovePlatformRoleUnlessLastAsync(Guid id, Guid role, Guid updatedBy, CancellationToken cancellationToken)
    {
        var holder = Builders<UserAggregate>.Filter.Eq(x => x.Id, id) & HasPlatformRole(role);
        var others = OtherActiveHolders(id, role);

        var collection = GetCollection<UserAggregate>();

        // El caso normal del ultimo se rechaza sin haber tocado su cuenta.
        if (await collection.Find(holder & ActiveAccounts()).AnyAsync(cancellationToken) && !await collection.Find(others).AnyAsync(cancellationToken))
        {
            return RoleAssignmentResult.LastHolder;
        }

        var removal = Builders<UserAggregate>.Update
            .Pull(x => x.Roles, role.ToString())
            .Set(x => x.UpdatedBy, updatedBy)
            .Set(x => x.UpdatedAt, SystemClock.Instance.GetCurrentInstant());

        // Desde aqui sin el token de quien llama: una cancelacion a medias quitaria el rol sin volver a contar.
        var before = await collection.FindOneAndUpdateAsync(holder, removal, cancellationToken: CancellationToken.None);

        if (before is null)
        {
            return RoleAssignmentResult.NothingToDo;
        }

        if (!before.IsActive || await collection.Find(others).AnyAsync(CancellationToken.None))
        {
            return RoleAssignmentResult.Applied;
        }

        var restore = Builders<UserAggregate>.Update
            .AddToSet(x => x.Roles, role.ToString())
            .Set(x => x.UpdatedBy, before.UpdatedBy)
            .Set(x => x.UpdatedAt, before.UpdatedAt);

        await collection.UpdateOneAsync(Builders<UserAggregate>.Filter.Eq(x => x.Id, id), restore, cancellationToken: CancellationToken.None);

        return RoleAssignmentResult.LastHolder;
    }

    /// <summary>
    /// Guarda el usuario entero menos sus roles de plataforma, que solo cambian con sus dos operaciones atomicas.
    /// </summary>
    /// <remarks>
    /// Reemplazar el documento devolveria los roles que se leyeron: guardar el perfil a la vez que se da o se quita el rol
    /// desharia ese cambio sin que nadie lo viera.
    /// </remarks>
    /// <typeparam name="TEntity">El tipo de la entidad.</typeparam>
    /// <param name="entity">La entidad.</param>
    /// <param name="cancellationToken">Token de cancelacion.</param>
    /// <returns>Una tarea que termina al guardar.</returns>
    public new Task UpdateAsync<TEntity>(TEntity entity, CancellationToken cancellationToken)
        where TEntity : class, IEntityBase
    {
        if (entity is not UserAggregate user)
        {
            return base.UpdateAsync(entity, cancellationToken);
        }

        var document = user.ToBsonDocument();

        document.Remove("_id");
        document.Remove(nameof(UserAggregate.Roles));

        var filter = Builders<UserAggregate>.Filter.Eq(x => x.Id, user.Id) & Builders<UserAggregate>.Filter.Eq(x => x.IsDeleted, false);

        return GetCollection<UserAggregate>().UpdateOneAsync(filter, new BsonDocument("$set", document), cancellationToken: cancellationToken);
    }

    private static FilterDefinition<UserAggregate> ActiveAccounts()
    {
        return Builders<UserAggregate>.Filter.Eq(x => x.IsActive, true) & Builders<UserAggregate>.Filter.Eq(x => x.IsDeleted, false);
    }

    private static FilterDefinition<UserAggregate> HasPlatformRole(Guid role)
    {
        return Builders<UserAggregate>.Filter.AnyEq(x => x.Roles, role.ToString());
    }

    private static FilterDefinition<UserAggregate> OtherActiveHolders(Guid id, Guid role)
    {
        return Builders<UserAggregate>.Filter.Ne(x => x.Id, id) & ActiveAccounts() & HasPlatformRole(role);
    }

    /// <inheritdoc/>
    public Task<RoleAssignmentResult> AddRoleAsync(Guid id, Guid tenantId, Guid role, Guid updatedBy, CancellationToken cancellationToken)
    {
        // AddToSet anade sobre el estado real del documento y no duplica: dos procesos concurrentes anaden
        // cada uno el suyo y ambos sobreviven. Reescribir el documento entero hacia que el ultimo ganara.
        var update = Builders<UserAggregate>.Update
            .AddToSet(RolesDeLaCopropiedad, role)
            .Set(x => x.UpdatedBy, updatedBy)
            .Set(x => x.UpdatedAt, SystemClock.Instance.GetCurrentInstant());

        return ApplyAsync(id, tenantId, update, cancellationToken);
    }

    /// <inheritdoc/>
    public Task<RoleAssignmentResult> RemoveRoleAsync(Guid id, Guid tenantId, Guid role, Guid updatedBy, CancellationToken cancellationToken)
    {
        var update = Builders<UserAggregate>.Update
            .Pull(RolesDeLaCopropiedad, role)
            .Set(x => x.UpdatedBy, updatedBy)
            .Set(x => x.UpdatedAt, SystemClock.Instance.GetCurrentInstant());

        return ApplyAsync(id, tenantId, update, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<bool> AddTenantAsync(Guid id, TenantEntity tenant, Guid updatedBy, CancellationToken cancellationToken)
    {
        // Se filtra por el identificador de la copropiedad, no por el objeto entero: si le cambiaran el
        // nombre, comparar el objeto completo la anadiria dos veces.
        var filter = Builders<UserAggregate>.Filter.Eq(x => x.Id, id)
            & Builders<UserAggregate>.Filter.Not(
                Builders<UserAggregate>.Filter.ElemMatch(x => x.Tenants, t => t.Id == tenant.Id));

        var update = Builders<UserAggregate>.Update
            .Push(x => x.Tenants, tenant)
            .Set(x => x.UpdatedBy, updatedBy)
            .Set(x => x.UpdatedAt, SystemClock.Instance.GetCurrentInstant());

        var result = await GetCollection<UserAggregate>()
            .UpdateOneAsync(filter, update, cancellationToken: cancellationToken);

        return result.ModifiedCount > 0;
    }

    /// <inheritdoc/>
    public Task<List<UserAggregate>> FindByTenantAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        // GetCollection y no FindAsync: el SDK deja fuera los usuarios dados de baja, y tambien guardan la membresia.
        var filter = Builders<UserAggregate>.Filter.ElemMatch(x => x.Tenants, t => t.Id == tenantId);

        return GetCollection<UserAggregate>().Find(filter).ToListAsync(cancellationToken);
    }

    /// <inheritdoc/>
    public Task<List<UserAggregate>> GetSnapshotPageAsync(Guid? tenant, int page, int pageSize, CancellationToken cancellationToken)
    {
        // El filtro va en la consulta: si se descartaran en memoria, una pagina saldria mas corta que su tamano y la foto
        // se daria por terminada antes de tiempo.
        var filter = Builders<UserAggregate>.Filter.Eq(x => x.IsDeleted, false);

        if (tenant.HasValue)
            filter &= Builders<UserAggregate>.Filter.ElemMatch(x => x.Tenants, t => t.Id == tenant.Value);

        return GetCollection<UserAggregate>()
            .Find(filter)
            .SortBy(x => x.Id)
            .Skip((page - 1) * pageSize)
            .Limit(pageSize)
            .ToListAsync(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<bool> RemoveTenantAsync(Guid id, Guid tenantId, CancellationToken cancellationToken)
    {
        var filter = Builders<UserAggregate>.Filter.Eq(x => x.Id, id)
            & Builders<UserAggregate>.Filter.ElemMatch(x => x.Tenants, t => t.Id == tenantId);

        var update = Builders<UserAggregate>.Update
            .PullFilter(x => x.Tenants, t => t.Id == tenantId)
            .Set(x => x.UpdatedAt, SystemClock.Instance.GetCurrentInstant());

        var result = await GetCollection<UserAggregate>().UpdateOneAsync(filter, update, cancellationToken: cancellationToken);

        return result.ModifiedCount > 0;
    }

    /// <inheritdoc/>
    public async Task<bool> ReactivateReleasedAsync(Guid id, Guid updatedBy, CancellationToken cancellationToken)
    {
        // La condición va en el filtro: solo se reactiva la cuenta que desactivó el sistema, nunca la que desactivó una
        // persona, y sin una lectura previa que deje ventana entre comprobar y escribir.
        var filter = Builders<UserAggregate>.Filter.Eq(x => x.Id, id)
            & Builders<UserAggregate>.Filter.Eq(x => x.IsActive, false)
            & Builders<UserAggregate>.Filter.Ne(x => x.ReleasedAt, null);

        var update = Builders<UserAggregate>.Update
            .Set(x => x.IsActive, true)
            .Set(x => x.ReleasedAt, null)
            .Set(x => x.UpdatedBy, updatedBy)
            .Set(x => x.UpdatedAt, SystemClock.Instance.GetCurrentInstant());

        var result = await GetCollection<UserAggregate>().UpdateOneAsync(filter, update, cancellationToken: cancellationToken);

        return result.ModifiedCount > 0;
    }

    /// <inheritdoc/>
    public async Task<bool> SetTenantPurgeAfterAsync(Guid id, Guid tenantId, Instant? purgeAfter, CancellationToken cancellationToken)
    {
        var update = Builders<UserAggregate>.Update
            .Set("Tenants.$.PurgeAfter", purgeAfter)
            .Set(x => x.UpdatedAt, SystemClock.Instance.GetCurrentInstant());

        var result = await ApplyAsync(id, tenantId, update, cancellationToken);

        return result != RoleAssignmentResult.TenantNotFound;
    }

    /// <summary>
    /// El operador posicional apunta a la copropiedad que casa con el filtro, asi que la escritura entra
    /// en la correcta sin tener que saber su indice.
    /// </summary>
    private const string RolesDeLaCopropiedad = "Tenants.$.Roles";

    private async Task<RoleAssignmentResult> ApplyAsync(Guid id, Guid tenantId, UpdateDefinition<UserAggregate> update, CancellationToken cancellationToken)
    {
        // La pertenencia va dentro del filtro: si el usuario no esta en esa copropiedad no casa ningun
        // documento, y eso se distingue de que el rol ya estuviera. Comprobarla antes con una lectura
        // dejaria una ventana entre la comprobacion y la escritura.
        var filter = Builders<UserAggregate>.Filter.Eq(x => x.Id, id)
            & Builders<UserAggregate>.Filter.ElemMatch(x => x.Tenants, t => t.Id == tenantId);

        var result = await GetCollection<UserAggregate>()
            .UpdateOneAsync(filter, update, cancellationToken: cancellationToken);

        if (result.MatchedCount == 0)
            return RoleAssignmentResult.TenantNotFound;

        // ModifiedCount en cero significa que no habia nada que cambiar: no es un fallo.
        return result.ModifiedCount > 0 ? RoleAssignmentResult.Applied : RoleAssignmentResult.NothingToDo;
    }

    /// <inheritdoc/>
    public Task<bool> ExistsByEmailAsync(string email, CancellationToken cancellationToken)
    {
        // Regex anclada y sin distinguir mayúsculas: Azure DocumentDB no admite collation (pendings/150).
        var pattern = new MongoDB.Bson.BsonRegularExpression($"^{System.Text.RegularExpressions.Regex.Escape(email.Trim())}$", "i");
        var filter = Builders<UserAggregate>.Filter.Regex(x => x.Email, pattern);

        return GetCollection<UserAggregate>().Find(filter).AnyAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<UserAggregate?> FindByEmailAsync(string email, CancellationToken cancellationToken)
    {
        // Regex anclada y sin distinguir mayúsculas, como ExistsByEmailAsync: Azure DocumentDB no admite collation.
        var pattern = new MongoDB.Bson.BsonRegularExpression($"^{System.Text.RegularExpressions.Regex.Escape(email.Trim())}$", "i");
        var filter = Builders<UserAggregate>.Filter.Regex(x => x.Email, pattern);

        return await GetCollection<UserAggregate>().Find(filter).FirstOrDefaultAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<bool> CreateIfAbsentAsync(UserAggregate user, CancellationToken cancellationToken)
    {
        try
        {
            await CreateAsync(user, cancellationToken);

            return true;
        }
        catch (MongoWriteException exception) when (exception.WriteError?.Category == ServerErrorCategory.DuplicateKey)
        {
            return false;
        }
    }
}
