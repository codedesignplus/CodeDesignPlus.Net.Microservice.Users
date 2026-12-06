namespace CodeDesignPlus.Net.Microservice.Users.Application.User.Commands.UpdateJob;

/// <summary>
/// Updates the job information of a user.
/// </summary>
/// <param name="Id">The identifier of the user. The route sets it: any value sent in the body is replaced. <example>58869df7-18a5-4980-af64-b37d57843240</example></param>
/// <param name="JobTitle">The job title. <example>Administradora</example></param>
/// <param name="CompanyName">The name of the company. <example>Conjunto Residencial Los Almendros</example></param>
/// <param name="Department">The department or area. <example>Administración</example></param>
/// <param name="EmployeeId">The identifier of the user in the payroll of the company. <example>EMP-0042</example></param>
/// <param name="EmployeeType">The kind of employment. <example>Employee</example></param>
/// <param name="EmployHireDate">When the user was hired, in UTC. <example>2024-02-01T13:00:00Z</example></param>
/// <param name="OfficeLocation">Where the user works. <example>Torre 1, oficina de administración</example></param>
[DtoGenerator]
public record UpdateJobCommand(Guid Id, string JobTitle, string CompanyName, string Department, string EmployeeId, string EmployeeType, Instant EmployHireDate, string OfficeLocation) : ICommand;

public class Validator : AbstractValidator<UpdateJobCommand>
{
    public Validator()
    {
        RuleFor(x => x.Id).NotEmpty().NotNull();
    }
}
