using System.ComponentModel;
using CodeDesignPlus.Net.Microservice.Users.Application.User.Commands.AddPlatformAdministrator;
using CodeDesignPlus.Net.Microservice.Users.Application.User.Commands.RemovePlatformAdministrator;
using CodeDesignPlus.Net.Microservice.Users.Application.User.Commands.UpdatePicture;
using CodeDesignPlus.Net.Security.Abstractions;
using CodeDesignPlus.Net.Core.Abstractions.Models.Pager;
using CodeDesignPlus.Net.Microservice.Users.Application.User.DataTransferObjects;

namespace CodeDesignPlus.Net.Microservice.Users.Rest.Controllers;

/// <summary>
/// Users: the people who use the platform, the residential complexes they belong to and the roles they have in each
/// one, with their contact and job information.
/// </summary>
/// <remarks>
/// Every operation needs a token.
/// </remarks>
/// <param name="mediator">Mediator instance for sending commands and queries.</param>
/// <param name="mapper">Mapper instance for mapping between DTOs and commands/queries.</param>
/// <param name="user">The user who makes the request.</param>
[Route("api/[controller]")]
[ApiController]
[Description("Usuarios")]
public class UserController(IMediator mediator, IMapper mapper, IUserContext user, IPlatformAdministratorRolePolicy rolePolicy) : ControllerBase
{
    /// <summary>
    /// Lists the users
    /// </summary>
    /// <remarks>
    /// Filter, sort and page with the query parameters. For example, the active users by last name:
    /// <c>filters=isActive=true&amp;orderBy=lastName</c>.
    /// </remarks>
    /// <param name="criteria">Filters, order and paging.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A page of users.</returns>
    [HttpGet]
    [Description("Consultar los usuarios")]
    [ProducesResponseType<Pagination<UserDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetUsers([FromQuery] C.Criteria criteria, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new GetAllUsersQuery(criteria), cancellationToken);

        return Ok(result);
    }

    /// <summary>
    /// Gets a user
    /// </summary>
    /// <param name="id">The identifier of the user.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The user.</returns>
    [HttpGet("{id}")]
    [Description("Consultar un usuario por id")]
    [ProducesResponseType<UserDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetUserById(Guid id, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new GetUsersByIdQuery(id), cancellationToken);

        return Ok(result);
    }

    /// <summary>
    /// Creates a user
    /// </summary>
    /// <remarks>
    /// The client generates the identifier, so the request can be sent again safely after a network failure.
    /// The email address must not belong to another user.
    /// </remarks>
    /// <param name="data">The user.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The user was created.</returns>
    [HttpPost]
    [Description("Crear un usuario")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> CreateUser([FromBody] CreateUserDto data, CancellationToken cancellationToken)
    {
        await mediator.Send(mapper.Map<CreateUserCommand>(data), cancellationToken);

        return NoContent();
    }

    /// <summary>
    /// Updates a user
    /// </summary>
    /// <remarks>
    /// Replaces the personal data of the user. The contact and job information do not change.
    /// </remarks>
    /// <param name="id">The identifier of the user.</param>
    /// <param name="data">The new personal data of the user.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The user was updated.</returns>
    [HttpPut("{id}")]
    [Description("Actualizar un usuario")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> UpdateUser(Guid id, [FromBody] UpdateUserDto data, CancellationToken cancellationToken)
    {
        data.Id = id;

        await mediator.Send(mapper.Map<UpdateUserCommand>(data), cancellationToken);

        return NoContent();
    }

    /// <summary>
    /// Deletes a user
    /// </summary>
    /// <param name="id">The identifier of the user.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The user was deleted.</returns>
    [HttpDelete("{id}")]
    [Description("Eliminar un usuario")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> DeleteUser(Guid id, CancellationToken cancellationToken)
    {
        await mediator.Send(new DeleteUserCommand(id), cancellationToken);

        return NoContent();
    }

    /// <summary>
    /// Adds a user to a residential complex
    /// </summary>
    /// <remarks>
    /// The user joins the complex without roles; give them one with the role operation.
    /// </remarks>
    /// <param name="id">The identifier of the user.</param>
    /// <param name="data">The residential complex.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The user was added to the residential complex.</returns>
    [HttpPost("{id}/tenant")]
    [Description("Agregar un usuario a una copropiedad")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> AddTenant(Guid id, [FromBody] AddTenantDto data, CancellationToken cancellationToken)
    {
        // Se comprueba aqui y no en el comando: ese mismo comando lo envian la compra y los demas servicios, sin sesion.
        await rolePolicy.EnsureCanChangeAccountAsync(id, cancellationToken);

        data.UserId = id;

        await mediator.Send(mapper.Map<AddTenantCommand>(data), cancellationToken);

        return NoContent();
    }

    /// <summary>
    /// Removes a user from a residential complex
    /// </summary>
    /// <remarks>
    /// The user loses every role they had in that complex. If one of them is the platform administrator role, only a platform administrator can do it.
    /// </remarks>
    /// <param name="id">The identifier of the user.</param>
    /// <param name="idTenant">The identifier of the residential complex.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The user was removed from the residential complex.</returns>
    [HttpDelete("{id}/tenant/{idTenant}")]
    [Description("Quitar un usuario de una copropiedad")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> RemoveTenant(Guid id, Guid idTenant, CancellationToken cancellationToken)
    {
        var command = new RemoveTenantCommand(id, idTenant);

        await mediator.Send(command, cancellationToken);

        return NoContent();
    }

    /// <summary>
    /// Gives a user a role in a residential complex
    /// </summary>
    /// <remarks>
    /// The residential complex goes in the body, so a user can be managed across all the complexes they belong to.
    /// If the user does not belong to the complex yet, they join it with that role. Giving a role the user already has changes nothing.
    /// The platform administrator role cannot be given here: it has its own operation.
    /// </remarks>
    /// <param name="id">The identifier of the user. Send the same one as <c>id</c> in the body.</param>
    /// <param name="data">The user, the role and the residential complex it applies to.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The role was given.</returns>
    [HttpPost("{id}/role")]
    [Description("Asignar un rol a un usuario en una copropiedad")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> AddRole(Guid id, [FromBody] AddRoleDto data, CancellationToken cancellationToken)
    {
        // Se comprueba aqui y no en el comando: ese mismo comando lo envian la compra y los demas servicios, sin sesion.
        await rolePolicy.EnsureCanChangeAccountAsync(id, cancellationToken);

        // Quien asigna el rol sale del token, nunca de la ruta ni del cuerpo.
        data.IdUser = user.IdUser;

        await mediator.Send(mapper.Map<AddRoleCommand>(data), cancellationToken);

        return NoContent();
    }

    /// <summary>
    /// Removes a role from a user in a residential complex
    /// </summary>
    /// <remarks>
    /// The user keeps the role in the other complexes. If the user is left without roles in the complex, they leave it;
    /// and if they are left without any complex or platform role, the user is deleted.
    /// Only a platform administrator can remove the platform administrator role.
    /// </remarks>
    /// <param name="id">The identifier of the user.</param>
    /// <param name="role">The identifier of the role in the roles catalog.</param>
    /// <param name="tenantId">The identifier of the residential complex the role is removed from.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The role was removed.</returns>
    [HttpDelete("{id}/role/{role}/tenant/{tenantId}")]
    [Description("Quitar un rol a un usuario en una copropiedad")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> RemoveRole(Guid id, Guid role, Guid tenantId, CancellationToken cancellationToken)
    {
        // Se comprueba aqui y no en el comando: ese mismo comando lo envian la compra y los demas servicios, sin sesion.
        await rolePolicy.EnsureCanChangeAccountAsync(id, cancellationToken);

        // Se retira solo de esa copropiedad. En las demas el usuario lo conserva, y por eso la ruta la
        // nombra en vez de darla por supuesta.
        var command = new RemoveRoleCommand(id, tenantId, role, user.IdUser);

        await mediator.Send(command, cancellationToken);

        return NoContent();
    }

    /// <summary>
    /// Makes a user a platform administrator
    /// </summary>
    /// <remarks>
    /// Only a platform administrator can do it, and the account must be active. It does not depend on any residential complex.
    /// If the user already is one, nothing changes.
    /// </remarks>
    /// <param name="id">The identifier of the user.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The user is a platform administrator.</returns>
    [HttpPost("{id}/platform-administrator")]
    [Description("Dar a un usuario el rol de administrador de la plataforma")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> AddPlatformAdministrator(Guid id, CancellationToken cancellationToken)
    {
        await mediator.Send(new AddPlatformAdministratorCommand(id), cancellationToken);

        return NoContent();
    }

    /// <summary>
    /// Removes the platform administrator role from a user
    /// </summary>
    /// <remarks>
    /// Only a platform administrator can do it, also on their own account, as long as another active one is left.
    /// The account is kept, even without residential complexes. If the user is not a platform administrator, nothing changes.
    /// </remarks>
    /// <param name="id">The identifier of the user.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The user is not a platform administrator.</returns>
    [HttpDelete("{id}/platform-administrator")]
    [Description("Quitar a un usuario el rol de administrador de la plataforma")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> RemovePlatformAdministrator(Guid id, CancellationToken cancellationToken)
    {
        await mediator.Send(new RemovePlatformAdministratorCommand(id), cancellationToken);

        return NoContent();
    }

    /// <summary>
    /// Updates the contact information of a user
    /// </summary>
    /// <param name="id">The identifier of the user.</param>
    /// <param name="data">The new contact information.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The contact information was updated.</returns>
    [HttpPatch("{id}/contact")]
    [Description("Actualizar la información de contacto de un usuario")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> UpdateContact(Guid id, [FromBody] UpdateContactDto data, CancellationToken cancellationToken)
    {
        data.Id = id;

        await mediator.Send(mapper.Map<UpdateContactCommand>(data), cancellationToken);

        return NoContent();
    }

    /// <summary>
    /// Updates the job information of a user
    /// </summary>
    /// <param name="id">The identifier of the user.</param>
    /// <param name="data">The new job information.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The job information was updated.</returns>
    [HttpPatch("{id}/job")]
    [Description("Actualizar la información laboral de un usuario")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> UpdateJob(Guid id, [FromBody] UpdateJobDto data, CancellationToken cancellationToken)
    {
        data.Id = id;

        await mediator.Send(mapper.Map<UpdateJobCommand>(data), cancellationToken);

        return NoContent();
    }

    /// <summary>
    /// Updates the profile of a user
    /// </summary>
    /// <remarks>
    /// Replaces the personal data, the contact information and the job information at once.
    /// </remarks>
    /// <param name="id">The identifier of the user.</param>
    /// <param name="data">The new profile.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The profile was updated.</returns>
    [HttpPut("{id}/profile")]
    [Description("Actualizar el perfil de un usuario")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> UpdateProfile(Guid id, [FromBody] UpdateProfileDto data, CancellationToken cancellationToken)
    {
        data.Id = id;

        await mediator.Send(mapper.Map<UpdateProfileCommand>(data), cancellationToken);

        return NoContent();
    }

    /// <summary>
    /// Sets the profile picture of a user
    /// </summary>
    /// <remarks>
    /// Upload the file to the file storage service first, then send its identifier, name and folder here.
    /// </remarks>
    /// <param name="id">The identifier of the user.</param>
    /// <param name="data">The file of the picture.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The picture was set.</returns>
    [HttpPatch("{id}/picture")]
    [Description("Cambiar la foto de perfil de un usuario")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> UpdatePicture(Guid id, [FromBody] UpdatePictureDto data, CancellationToken cancellationToken)
    {
        var command = mapper.Map<UpdatePictureCommand>(data);
        
        command = command with { UserId = id };

        await mediator.Send(command, cancellationToken);

        return NoContent();
    }
}