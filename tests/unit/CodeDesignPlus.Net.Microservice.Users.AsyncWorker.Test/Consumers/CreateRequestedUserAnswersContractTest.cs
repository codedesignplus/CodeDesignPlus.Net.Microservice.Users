using System.Collections.Generic;
using CodeDesignPlus.Net.Microservice.Users.Domain.DomainEvents;

namespace CodeDesignPlus.Net.Microservice.Users.AsyncWorker.Test.Consumers;

/// <summary>
/// Fija el JSON de las dos respuestas al pedido de alta por mensajes: ms-organization las lee con sus propias copias de los
/// eventos y las prueba contra estas mismas cadenas (pendings/748).
/// </summary>
public class CreateRequestedUserAnswersContractTest
{
    private static readonly Guid User = Guid.Parse("7016cc93-cd49-4430-a3d4-0a02f92146f8");
    private static readonly Guid Requested = Guid.Parse("3c4d5e6f-7a8b-4c9d-8e0f-1a2b3c4d5e6f");
    private static readonly Guid Request = Guid.Parse("6f1c2a9e-3b4d-4e5f-8a7b-9c0d1e2f3a4b");
    private static readonly Guid Tenant = Guid.Parse("9b3e7c1a-2f4d-4e8b-a6c5-1d0f3e7a9b24");
    private static readonly Guid EventId = Guid.Parse("1d2e3f4a-5b6c-4d7e-8f9a-0b1c2d3e4f5a");
    private static readonly Instant At = Instant.FromUtc(2026, 12, 5, 14, 30, 15);

    [Fact]
    public void Serialize_Completed_KeepsTheContractReadByMsOrganization()
    {
        // Act
        var json = JsonSerializer.Serialize(new UserCreationRequestCompletedDomainEvent(User, Request, Requested, "Constructora Andina", "S.A.S.", "obras@andina.co", true, Tenant, EventId, At));

        // Assert
        Assert.Equal("""{"RequestId":"6f1c2a9e-3b4d-4e5f-8a7b-9c0d1e2f3a4b","RequestedUserId":"3c4d5e6f-7a8b-4c9d-8e0f-1a2b3c4d5e6f","FirstName":"Constructora Andina","LastName":"S.A.S.","Email":"obras@andina.co","Reused":true,"Tenant":"9b3e7c1a-2f4d-4e8b-a6c5-1d0f3e7a9b24","AggregateId":"7016cc93-cd49-4430-a3d4-0a02f92146f8","EventId":"1d2e3f4a-5b6c-4d7e-8f9a-0b1c2d3e4f5a","OccurredAt":"2026-12-05T14:30:15Z","Metadata":{}}""", json);
    }

    [Fact]
    public void Serialize_Rejected_KeepsTheContractReadByMsOrganization()
    {
        // Act
        var json = JsonSerializer.Serialize(new UserCreationRequestRejectedDomainEvent(Requested, Request, "206", new Dictionary<string, string> { ["es"] = "Cuenta desactivada." }, Tenant, EventId, At));

        // Assert
        Assert.Equal("""{"RequestId":"6f1c2a9e-3b4d-4e5f-8a7b-9c0d1e2f3a4b","Code":"206","Messages":{"es":"Cuenta desactivada."},"Tenant":"9b3e7c1a-2f4d-4e8b-a6c5-1d0f3e7a9b24","AggregateId":"3c4d5e6f-7a8b-4c9d-8e0f-1a2b3c4d5e6f","EventId":"1d2e3f4a-5b6c-4d7e-8f9a-0b1c2d3e4f5a","OccurredAt":"2026-12-05T14:30:15Z","Metadata":{}}""", json);
    }

    [Fact]
    public void Create_WithAnotherAccount_MarksItAsReused()
    {
        // Arrange
        var existing = Domain.UserAggregate.Create(User, "Constructora Andina", "S.A.S.", "obras@andina.co", "+573001234567", null, "900123456-7", new Domain.ValueObjects.DocumentType(Guid.NewGuid(), "NIT", "31"), true, Domain.ValueObjects.DocumentCheckDigitRules.None);

        // Act
        var answer = UserCreationRequestCompletedDomainEvent.Create(existing, Request, Requested, Tenant);

        // Assert
        Assert.True(answer.Reused);
    }
}
