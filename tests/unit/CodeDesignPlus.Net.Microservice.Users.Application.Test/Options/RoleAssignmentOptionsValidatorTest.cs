namespace CodeDesignPlus.Net.Microservice.Users.Application.Test.Options;

public class RoleAssignmentOptionsValidatorTest
{
    private static readonly Guid Role = Guid.NewGuid();
    private static readonly Guid OtherRole = Guid.NewGuid();

    public static TheoryData<Guid, Guid, bool> Cases => new()
    {
        { Role, OtherRole, true },
        { Guid.Empty, OtherRole, false },
        { Role, Guid.Empty, false },
        { Role, Role, false }
    };

    [Theory]
    [MemberData(nameof(Cases))]
    public void Validate_RequiresTwoDifferentRoles(Guid administration, Guid platformAdministrator, bool expected)
    {
        // Arrange
        var options = new RoleAssignmentOptions { AdministrationRole = administration, PlatformAdministratorRole = platformAdministrator };

        // Act
        var result = new RoleAssignmentOptionsValidator().Validate(null, options);

        // Assert
        Assert.Equal(expected, result.Succeeded);
    }
}
