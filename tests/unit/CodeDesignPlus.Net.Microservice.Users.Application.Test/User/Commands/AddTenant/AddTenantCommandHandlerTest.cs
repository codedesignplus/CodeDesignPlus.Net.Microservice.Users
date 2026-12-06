using System.Threading;
using System.Threading.Tasks;
using CodeDesignPlus.Net.Cache.Abstractions;
using CodeDesignPlus.Net.Microservice.Users.Application.User.Commands.AddTenant;
using CodeDesignPlus.Net.Microservice.Users.Domain.DomainEvents;
using Moq;
using Xunit;

namespace CodeDesignPlus.Net.Microservice.Users.Application.Test.User.Commands.AddTenant;

public class AddTenantCommandHandlerTest
{
    [Fact]
    public async Task Handle_RequestIsNull_ThrowsInvalidRequestException()
    {
        // Arrange
        var repositoryMock = new Mock<IUserRepository>();
        var userContextMock = new Mock<IUserContext>();
        var pubSubMock = new Mock<IPubSub>();
        var cacheManagerMock = new Mock<ICacheManager>();

        var handler = new AddTenantCommandHandler(repositoryMock.Object, pubSubMock.Object, cacheManagerMock.Object);

        // Act & Assert
        var exception = await Assert.ThrowsAsync<CodeDesignPlusException>(async () => await handler.Handle(null!, CancellationToken.None));

        Assert.Equal(Errors.InvalidRequest.GetMessage(), exception.Message);
        Assert.Equal(Errors.InvalidRequest.GetCode(), exception.Code);
        Assert.Equal(Layer.Application, exception.Layer);
    }

    [Fact]
    public async Task Handle_UserNotFound_ThrowsUserNotFoundException()
    {
        // Arrange
        var repositoryMock = new Mock<IUserRepository>();
        var userContextMock = new Mock<IUserContext>();
        var pubSubMock = new Mock<IPubSub>();
        var cacheManagerMock = new Mock<ICacheManager>();

        repositoryMock
            .Setup(r => r.FindAsync<UserAggregate>(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((UserAggregate)null!);

        var handler = new AddTenantCommandHandler(repositoryMock.Object, pubSubMock.Object, cacheManagerMock.Object);

        var command = new AddTenantCommand(Guid.NewGuid(), new TenantDto { Id = Guid.NewGuid(), Name = "TestTenant" });

        // Act & Assert
        var exception = await Assert.ThrowsAsync<CodeDesignPlusException>(async () => await handler.Handle(command, CancellationToken.None));

        Assert.Equal(Errors.UserNotFound.GetMessage(), exception.Message);
        Assert.Equal(Errors.UserNotFound.GetCode(), exception.Code);
        Assert.Equal(Layer.Application, exception.Layer);
    }

    [Fact]
    public async Task Handle_ValidRequest_UpdatesRepositoryAndPublishesEvents()
    {
        // Arrange
        var repositoryMock = new Mock<IUserRepository>();
        var userContextMock = new Mock<IUserContext>();
        var pubSubMock = new Mock<IPubSub>();
        var cacheManagerMock = new Mock<ICacheManager>();

        var aggregate = UserAggregate.Create(Guid.NewGuid(), "John", "Doe", "john@fake.com", "1234567890", "JD", "1234567890", new DocumentType(Guid.NewGuid(), "Cédula de Ciudadanía", "CC"), true, DocumentCheckDigitRules.None);

        repositoryMock.Setup(r => r.FindAsync<UserAggregate>(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
                      .ReturnsAsync(aggregate);

        userContextMock.SetupGet(u => u.IdUser).Returns(Guid.NewGuid());

        var handler = new AddTenantCommandHandler(repositoryMock.Object, pubSubMock.Object, cacheManagerMock.Object);

        var command = new AddTenantCommand(aggregate.Id, new TenantDto { Id = Guid.NewGuid(), Name = "TestTenant" });

        repositoryMock
            .Setup(r => r.AddTenantAsync(It.IsAny<Guid>(), It.IsAny<Domain.Entities.TenantEntity>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        // Act
        await handler.Handle(command, CancellationToken.None);

        // Assert
        repositoryMock.Verify(r => r.AddTenantAsync(command.UserId, It.IsAny<Domain.Entities.TenantEntity>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Once);
        repositoryMock.Verify(r => r.UpdateAsync(It.IsAny<UserAggregate>(), It.IsAny<CancellationToken>()), Times.Never);
        pubSubMock.Verify(p => p.PublishAsync(It.IsAny<IReadOnlyList<IDomainEvent>>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Handle_ValidRequest_PublishesWhetherTheUserBoughtTheTenant(bool byPurchase)
    {
        // Arrange
        var repositoryMock = new Mock<IUserRepository>();
        var pubSubMock = new Mock<IPubSub>();
        var aggregate = UserAggregate.Create(Guid.NewGuid(), "John", "Doe", "john@fake.com", "1234567890", "JD", "1234567890", new DocumentType(Guid.NewGuid(), "Cédula de Ciudadanía", "CC"), true, DocumentCheckDigitRules.None);
        IReadOnlyList<IDomainEvent>? published = null;

        repositoryMock.Setup(r => r.FindAsync<UserAggregate>(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(aggregate);
        repositoryMock
            .Setup(r => r.AddTenantAsync(It.IsAny<Guid>(), It.IsAny<Domain.Entities.TenantEntity>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        pubSubMock
            .Setup(p => p.PublishAsync(It.IsAny<IReadOnlyList<IDomainEvent>>(), It.IsAny<CancellationToken>()))
            .Callback<IReadOnlyList<IDomainEvent>, CancellationToken>((events, _) => published = events)
            .Returns(Task.CompletedTask);

        var handler = new AddTenantCommandHandler(repositoryMock.Object, pubSubMock.Object, new Mock<ICacheManager>().Object);
        var command = new AddTenantCommand(aggregate.Id, new TenantDto { Id = Guid.NewGuid(), Name = "TestTenant" }, byPurchase);

        // Act
        await handler.Handle(command, CancellationToken.None);

        // Assert
        var tenantAdded = Assert.IsType<TenantAddedDomainEvent>(Assert.Single(published!));
        Assert.Equal(byPurchase, tenantAdded.ByPurchase);
    }
}
