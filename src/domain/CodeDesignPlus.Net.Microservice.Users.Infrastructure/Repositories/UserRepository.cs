using CodeDesignPlus.Net.Microservice.Users.Domain.Entities;

namespace CodeDesignPlus.Net.Microservice.Users.Infrastructure.Repositories;

public class UserRepository(IServiceProvider serviceProvider, IOptions<MongoOptions> mongoOptions, ILogger<UserRepository> logger)
    : RepositoryBase(serviceProvider, mongoOptions, logger), IUserRepository
{
    /// <inheritdoc/>
    public async Task<bool> DeactivateUnlessLastAsync(Guid id, Guid role, CancellationToken cancellationToken)
    {
        var account = Builders<UserAggregate>.Filter.Eq(x => x.Id, id);

        var others = Builders<UserAggregate>.Filter.Ne(x => x.Id, id)
            & Builders<UserAggregate>.Filter.Eq(x => x.IsActive, true)
            & Builders<UserAggregate>.Filter.Eq(x => x.IsDeleted, false)
            & Builders<UserAggregate>.Filter.AnyEq(x => x.Roles, role.ToString());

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
