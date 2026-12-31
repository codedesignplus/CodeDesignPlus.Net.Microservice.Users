using CodeDesignPlus.Net.Microservice.Users.Application.User.Commands.AddRole;
using CodeDesignPlus.Net.Microservice.Users.Application.User.Commands.AddTenant;
using CodeDesignPlus.Net.Microservice.Users.Application.User.Commands.DeleteReleasedUser;
using CodeDesignPlus.Net.Microservice.Users.Application.User.Commands.FindOrCreateUser;
using CodeDesignPlus.Net.Microservice.Users.Application.User.Commands.RemoveRole;
using CodeDesignPlus.Net.Microservice.Users.Application.User.Queries.GetUsersById;
using Google.Protobuf.WellKnownTypes;
using CodeDesignPlus.Net.Exceptions.Extensions;
using CodeDesignPlus.Net.Microservice.Users.Application.Options;
using Microsoft.Extensions.Options;

namespace CodeDesignPlus.Net.Microservice.Users.gRpc.Services;

public class UserService(IMediator mediator, IOptions<RoleAssignmentOptions> roles) : Users.UsersBase
{
    public override async Task<Empty> AddGroupToUser(AddGroupRequest request, ServerCallContext context)
    {
        if (!Guid.TryParse(request.Id, out Guid id))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Invalid Id"));

        if (!Guid.TryParse(request.Tenant, out Guid tenantId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Invalid Tenant"));

        // El rol es el identificador del catalogo, el mismo en todos los entornos. Antes llegaba el
        // nombre, y comparar nombres contra identificadores no casa nunca.
        if (!Guid.TryParse(request.Role, out Guid role))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Invalid Role"));

        RejectPlatformAdministratorRole(role);

        var user = await mediator.Send(new GetUsersByIdQuery(id), context.CancellationToken);

        var tenant = user.Tenants.FirstOrDefault(x => x.Id == tenantId);

        if (tenant is not null && tenant.Roles.Contains(role))
            return new Empty();

        var command = new AddRoleCommand(id, tenantId, role, Guid.NewGuid());

        await mediator.Send(command, context.CancellationToken);

        return new Empty();
    }

    public override async Task<Empty> RemoveGroupFromUser(RemoveGroupRequest request, ServerCallContext context)
    {
        if (!Guid.TryParse(request.Id, out Guid id))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Invalid Id"));

        if (!Guid.TryParse(request.Tenant, out Guid tenantId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Invalid Tenant"));

        if (!Guid.TryParse(request.Role, out Guid role))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Invalid Role"));

        RejectPlatformAdministratorRole(role);

        UserDto user;

        try
        {
            user = await mediator.Send(new GetUsersByIdQuery(id), context.CancellationToken);
        }
        catch (CodeDesignPlusException exception) when (exception.Code == Application.Errors.UserNotFound.GetCode())
        {
            // Un usuario que ya no existe no tiene rol que perder. Pasa al borrar a un portero cuyo contrato ya se
            // termino: al terminarlo se le quito el ultimo rol y ms-users borro la cuenta (pendings/211). Fallar
            // aqui solo llenaria la cola de descartes con una revocacion ya cumplida.
            return new Empty();
        }

        var tenant = user.Tenants.FirstOrDefault(x => x.Id == tenantId);

        // Se retira solo de esta copropiedad: en las demas el usuario conserva el rol.
        if (tenant is null || !tenant.Roles.Contains(role))
            return new Empty();

        var command = new RemoveRoleCommand(id, tenantId, role, Guid.NewGuid(), request.KeepAccount);

        await mediator.Send(command, context.CancellationToken);

        return new Empty();
    }

    /// <summary>
    /// Borra la cuenta que quedó desactivada por no tener nada, si sigue así.
    /// </summary>
    /// <param name="request">El usuario.</param>
    /// <param name="context">El contexto de la llamada.</param>
    /// <returns>Si se borró.</returns>
    public override async Task<DeleteReleasedUserResponse> DeleteReleasedUser(DeleteReleasedUserRequest request, ServerCallContext context)
    {
        if (!Guid.TryParse(request.Id, out Guid id))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Invalid Id"));

        var deleted = await mediator.Send(new DeleteReleasedUserCommand(id, Guid.NewGuid()), context.CancellationToken);

        return new DeleteReleasedUserResponse { Deleted = deleted };
    }

    public override async Task<Empty> AddTenantToUser(AddTenantRequest request, ServerCallContext context)
    {
        if (!Guid.TryParse(request.Id, out Guid id))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Invalid Id"));

        if (!Guid.TryParse(request.Tenant.Id, out Guid idTenant))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Invalid Tenant Id"));

        var user = await mediator.Send(new GetUsersByIdQuery(id), context.CancellationToken);

        if (user.Tenants.Any(x => x.Id == idTenant))
            return new Empty();


        var command = new AddTenantCommand(id, new TenantDto
        {
            Id = idTenant,
            Name = request.Tenant.Name,
        });

        await mediator.Send(command, context.CancellationToken);

        return new Empty();
    }

    /// <summary>
    /// Ultimo recurso del directorio de roles, cuando la cache compartida no tiene la instantanea.
    /// </summary>
    /// <remarks>
    /// Devuelve el mapa completo y no los roles de una copropiedad: asi un usuario que cambia de
    /// copropiedad en la misma sesion no provoca una llamada por cada cambio.
    /// </remarks>
    public override async Task<GetUserRolesResponse> GetUserRoles(GetUserRolesRequest request, ServerCallContext context)
    {
        if (!Guid.TryParse(request.Id, out Guid id))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Invalid Id"));

        var user = await mediator.Send(new GetUsersByIdQuery(id), context.CancellationToken);

        if (user is null)
            throw new RpcException(new Status(StatusCode.NotFound, "User not found"));

        var response = new GetUserRolesResponse();

        response.Platform.AddRange(user.Roles ?? []);

        foreach (var tenant in user.Tenants)
        {
            var roles = new TenantRoles { Tenant = tenant.Id.ToString() };

            roles.Roles.AddRange(tenant.Roles.Select(x => x.ToString()));

            response.Tenants.Add(roles);
        }

        return response;
    }

    /// <summary>
    /// Busca la cuenta de una persona por su correo y, si no hay, la crea y la asocia al tenant.
    /// </summary>
    /// <remarks>
    /// Un rechazo de negocio (la cuenta la desactivó un administrador, un documento inválido) o un pedido incompleto no son
    /// un error de la llamada: van en la respuesta con su código y su mensaje en cada idioma, y quien llama no los
    /// reintenta. Lo que sí puede salir bien al reintentar —el tenant que el directorio todavía no conoce, una base que no
    /// contesta— sale como error de la llamada, con <see cref="StatusCode.Unavailable"/> en el primer caso.
    /// </remarks>
    /// <param name="request">La persona y el tenant.</param>
    /// <param name="context">El contexto de la llamada.</param>
    /// <returns>La cuenta que quedó, o el rechazo.</returns>
    public override async Task<FindOrCreateUserResponse> FindOrCreateUser(FindOrCreateUserRequest request, ServerCallContext context)
    {
        if (!Guid.TryParse(request.Id, out Guid id) || !Guid.TryParse(request.Tenant, out Guid tenant) || !Guid.TryParse(request.DocumentType?.Id, out Guid documentTypeId))
        {
            return Rejected(Application.Errors.UserCreationRequestIsInvalid);
        }

        var documentType = new Domain.ValueObjects.DocumentType(documentTypeId, request.DocumentType!.Value, request.DocumentType.Code);
        var command = new FindOrCreateUserCommand(id, request.FirstName, request.LastName, request.DisplayName, request.Email, request.Phone, request.DocumentNumber, documentType, tenant);

        try
        {
            var result = await mediator.Send(command, context.CancellationToken);

            return new FindOrCreateUserResponse { UserId = result.UserId.ToString(), FirstName = result.FirstName, LastName = result.LastName, Email = result.Email, Reused = result.Reused };
        }
        catch (CodeDesignPlusException exception) when (exception.Code == Application.Errors.TenantCouldNotBeResolved.GetCode())
        {
            // El directorio todavía no conoce el tenant: es cuestión de tiempo, no del pedido.
            throw new RpcException(new Status(StatusCode.Unavailable, exception.Message));
        }
        catch (CodeDesignPlusException exception) when (exception.IsBusinessError)
        {
            return Rejected(exception.Error ?? new Error(exception.Code));
        }
        catch (ValidationException)
        {
            return Rejected(Application.Errors.UserCreationRequestIsInvalid);
        }
    }

    /// <summary>
    /// La respuesta de un rechazo, con el mensaje en cada idioma del catálogo.
    /// </summary>
    /// <summary>
    /// El rol de administrador de la plataforma no se da ni se quita entre servicios: aqui no hay una persona que lo pida.
    /// </summary>
    private void RejectPlatformAdministratorRole(Guid role)
    {
        if (role != roles.Value.PlatformAdministratorRole)
        {
            return;
        }

        var error = Application.Errors.PlatformAdministratorRoleIsRestricted;

        throw new RpcException(new Status(StatusCode.PermissionDenied, error.GetMessage(ErrorLanguage.Current)), new Metadata { { "Code", error.Code } });
    }

    private static FindOrCreateUserResponse Rejected(Error error)
    {
        var response = new FindOrCreateUserResponse { ErrorCode = error.Code };

        foreach (var language in ErrorCatalog.Languages)
        {
            response.ErrorMessages[language] = error.GetMessage(language);
        }

        return response;
    }
}
