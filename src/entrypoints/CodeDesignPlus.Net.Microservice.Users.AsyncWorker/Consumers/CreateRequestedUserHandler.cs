using CodeDesignPlus.Net.Exceptions;
using CodeDesignPlus.Net.Exceptions.Guards;
using CodeDesignPlus.Net.Microservice.Users.Application.User.Commands.AddTenant;
using CodeDesignPlus.Net.Microservice.Users.Application.User.Commands.CreateUser;
using CodeDesignPlus.Net.Microservice.Users.Application.User.DataTransferObjects;
using CodeDesignPlus.Net.Microservice.Users.AsyncWorker.DomainEvents;
using CodeDesignPlus.Net.Microservice.Users.Domain.DomainEvents;
using CodeDesignPlus.Net.Microservice.Users.Domain.Repositories;
using CodeDesignPlus.Net.Security.Abstractions;
using FluentValidation;
using Mediator;
using Microsoft.Extensions.Logging;
using ApplicationErrors = CodeDesignPlus.Net.Microservice.Users.Application.Errors;

namespace CodeDesignPlus.Net.Microservice.Users.AsyncWorker.Consumers;

/// <summary>
/// Da de alta a la persona que pide otro servicio por mensajes con el mismo camino de la pantalla al invitar a alguien, y
/// le contesta con el usuario que quedó o con el motivo del rechazo (pendings/748).
/// </summary>
/// <remarks>
/// <para>
/// Es lo que hacen <c>UserSearchOrInvite</c> y <c>usePendingInvite</c> en el frontend: si ya hay una cuenta con ese correo se
/// usa esa (pendings/215), salvo que la haya desactivado un administrador, que no se reutiliza ni deja crear otra
/// (pendings/744); si no, <see cref="CreateUserCommand"/> la crea —y con ella salen la cuenta del proveedor de identidad y
/// su correo— y <see cref="AddTenantCommand"/> la asocia a la copropiedad. A una cuenta que ya existía no se le asocia la
/// copropiedad aquí: la pantalla tampoco lo hace, porque al darle el rol se asocia sola. El rol no es de este paso.
/// </para>
/// <para>
/// Un pedido repetido (el que pide no oyó la respuesta) encuentra la cuenta que creó el primero con el mismo identificador
/// y contesta lo mismo. Un error de infraestructura se lanza, y el bus lo reintenta.
/// </para>
/// </remarks>
/// <param name="sender">El mediador.</param>
/// <param name="repository">El repositorio de usuarios.</param>
/// <param name="tenantDirectory">El directorio de copropiedades, de donde sale el nombre de la copropiedad.</param>
/// <param name="pubSub">El bus de eventos.</param>
/// <param name="logger">El registro.</param>
[QueueName<UserAggregate>("CreateRequestedUserHandler")]
public class CreateRequestedUserHandler(ISender sender, IUserRepository repository, ITenantDirectory tenantDirectory, IPubSub pubSub, ILogger<CreateRequestedUserHandler> logger) : IEventHandler<UserCreationRequestedDomainEvent>
{
    /// <inheritdoc/>
    public async Task HandleAsync(UserCreationRequestedDomainEvent data, CancellationToken token)
    {
        var existing = string.IsNullOrWhiteSpace(data.Email) ? null : await repository.FindByEmailAsync(data.Email, token);

        if (existing is not null && existing.Id != data.UserId)
        {
            await AnswerExistingAsync(data, existing, token);

            return;
        }

        try
        {
            await sender.Send(new CreateUserCommand(data.UserId, data.FirstName, data.LastName, data.DisplayName, data.Email, data.Phone, data.DocumentNumber, data.DocumentType, true), token);

            var snapshot = await tenantDirectory.GetSnapshotAsync(data.Tenant, token);

            ApplicationGuard.IsNull(snapshot, ApplicationErrors.TenantCouldNotBeResolved);

            await sender.Send(new AddTenantCommand(data.UserId, new TenantDto { Id = data.Tenant, Name = snapshot.Name }), token);
        }
        catch (CodeDesignPlusException exception) when (exception.IsBusinessError && exception.Code != ApplicationErrors.TenantCouldNotBeResolved.Code)
        {
            logger.LogInformation("User requested by {RequestId} rejected with {Code}", data.AggregateId, exception.Code);

            await RejectAsync(data, exception.Error ?? new Error(exception.Code), token);

            return;
        }
        catch (ValidationException exception)
        {
            logger.LogInformation("User requested by {RequestId} is invalid: {Errors}", data.AggregateId, exception.Message);

            await RejectAsync(data, ApplicationErrors.UserCreationRequestIsInvalid, token);

            return;
        }

        var created = await repository.FindAsync<UserAggregate>(data.UserId, token);

        await pubSub.PublishAsync(UserCreationRequestCompletedDomainEvent.Create(created!, data.AggregateId, data.UserId, data.Tenant), token);
    }

    /// <summary>
    /// Contesta con la cuenta que ya tenía ese correo, o la rechaza si la desactivó un administrador.
    /// </summary>
    private async Task AnswerExistingAsync(UserCreationRequestedDomainEvent data, UserAggregate existing, CancellationToken token)
    {
        // La que desactivó el sistema (sin nada que la ate) se reactiva al darle el rol; la que desactivó una persona, no.
        if (!existing.IsActive && existing.ReleasedAt is null)
        {
            logger.LogInformation("User requested by {RequestId} rejected: the account {UserId} with that email was deactivated by hand", data.AggregateId, existing.Id);

            await RejectAsync(data, ApplicationErrors.UserEmailBelongsToDeactivatedAccount.With(data.Email), token);

            return;
        }

        await pubSub.PublishAsync(UserCreationRequestCompletedDomainEvent.Create(existing, data.AggregateId, data.UserId, data.Tenant), token);
    }

    /// <summary>
    /// Publica el rechazo con el mensaje en cada idioma del catálogo.
    /// </summary>
    private Task RejectAsync(UserCreationRequestedDomainEvent data, Error error, CancellationToken token)
    {
        var messages = ErrorCatalog.Languages.ToDictionary(language => language, error.GetMessage);

        return pubSub.PublishAsync(UserCreationRequestRejectedDomainEvent.Create(data.UserId, data.AggregateId, error.Code, messages, data.Tenant), token);
    }
}
