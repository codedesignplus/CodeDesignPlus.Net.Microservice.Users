using Newtonsoft.Json;

namespace CodeDesignPlus.Net.Microservice.Users.Domain.ValueObjects;

/// <summary>
/// Where the user works and what they do there.
/// </summary>
public sealed class JobInfo
{
    /// <summary>
    /// The job title.
    /// </summary>
    /// <example>Administradora</example>
    public string? JobTitle { get; private set; }

    /// <summary>
    /// The name of the company.
    /// </summary>
    /// <example>Conjunto Residencial Los Almendros</example>
    public string? CompanyName { get; private set; }

    /// <summary>
    /// The department or area.
    /// </summary>
    /// <example>Administración</example>
    public string? Department { get; private set; }

    /// <summary>
    /// The identifier of the user in the payroll of the company.
    /// </summary>
    /// <example>EMP-0042</example>
    public string? EmployeeId { get; private set; }

    /// <summary>
    /// The kind of employment.
    /// </summary>
    /// <example>Employee</example>
    public string? EmployeeType { get; private set; }

    /// <summary>
    /// When the user was hired, in UTC.
    /// </summary>
    /// <example>2024-02-01T13:00:00Z</example>
    public Instant? EmployHireDate { get; private set; }

    /// <summary>
    /// Where the user works.
    /// </summary>
    /// <example>Torre 1, oficina de administración</example>
    public string? OfficeLocation { get; private set; }

    public JobInfo()
    {

    }

    [JsonConstructor]
    public JobInfo(string jobTitle, string companyName, string department, string employeeId, string employeeType, Instant? employHireDate, string officeLocation)
    {
        JobTitle = jobTitle;
        CompanyName = companyName;
        Department = department;
        EmployeeId = employeeId;
        EmployeeType = employeeType;
        EmployHireDate = employHireDate;
        OfficeLocation = officeLocation;
    }

    public static JobInfo Create(string jobTitle, string companyName, string department, string employeeId, string employeeType, Instant? employHireDate, string officeLocation)
    {
        return new JobInfo(jobTitle, companyName, department, employeeId, employeeType, employHireDate, officeLocation);
    }
}
