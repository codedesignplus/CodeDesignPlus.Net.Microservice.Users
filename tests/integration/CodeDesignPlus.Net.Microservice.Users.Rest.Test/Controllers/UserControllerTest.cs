using System;
using CodeDesignPlus.Net.Core.Abstractions.Models.Pager;
using CodeDesignPlus.Net.Microservice.Users.Domain;
using CodeDesignPlus.Net.Microservice.Users.Domain.Repositories;
using CodeDesignPlus.Net.Microservice.Users.Rest.Test.Helpers;
using CodeDesignPlus.Net.Security.Abstractions;
using Microsoft.Extensions.DependencyInjection;

namespace CodeDesignPlus.Net.Microservice.Users.Rest.Test.Controllers;

public class UserControllerTest : ServerBase<Program>, IClassFixture<Server<Program>>
{
    public UserControllerTest(Server<Program> server) : base(server)
    {
        server.InMemoryCollection = (x) =>
        {
            x.Add("Vault:Enable", "false");
            x.Add("Vault:Address", "http://localhost:8200");
            x.Add("Vault:Token", "root");
            x.Add("Solution", "CodeDesignPlus");
            x.Add("AppName", "my-test");
            x.Add("RabbitMQ:UserName", "guest");
            x.Add("RabbitMQ:Password", "guest");
            x.Add("Security:ValidAudiences:0", Guid.NewGuid().ToString());
            x.Add("Security:ValidIssuer", "https://login.microsoftonline.com/00000000-0000-0000-0000-000000000000/v2.0");
            x.Add("ServiceBus:Enable", "false");
            x.Add("RabbitMQ:Enable", "true");
            // The compose stack does not wait for the broker to be ready: give the first connection up to 50 s.
            x.Add("RabbitMQ:RetryInterval", "5000");
        };

        // The stack has no ms-tenants: the snapshot of the tenant sent in X-Tenant comes from a fake.
        server.ConfigureServices = (services) =>
        {
            services.AddSingleton<ITenantDirectory, FakeTenantDirectory>();
        };
    }

    [Fact]
    public async Task GetUsers_ReturnOk()
    {
        var User = await this.CreateUserAsync();

        var response = await this.RequestAsync("http://localhost/api/User", null, HttpMethod.Get);

        Assert.NotNull(response);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var json = await response.Content.ReadAsStringAsync();

        var users = JsonSerializer.Deserialize<Pagination<UserDto>>(json);

        Assert.NotNull(users);
        Assert.NotEmpty(users.Data);
        Assert.Contains(users.Data, x => x.Id == User.Id);
    }

    [Fact]
    public async Task GetUserById_ReturnOk()
    {
        var userCreated = await this.CreateUserAsync();

        var response = await this.RequestAsync($"http://localhost/api/User/{userCreated.Id}", null, HttpMethod.Get);

        var json = await response.Content.ReadAsStringAsync();

        Assert.NotNull(response);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);


        var user = JsonSerializer.Deserialize<UserDto>(json);

        Assert.NotNull(user);
        Assert.Equal(userCreated.Id, user.Id);
        Assert.Equal(userCreated.FirstName, user.FirstName);
        Assert.Equal(userCreated.LastName, user.LastName);
        Assert.Equal(userCreated.Email, user.Email);
        Assert.Equal(userCreated.Phone, user.Phone);
        Assert.Equal(userCreated.DisplayName, user.DisplayName);
    }

    [Fact]
    public async Task CreateUser_ReturnNoContent()
    {
        var data = new CreateUserDto()
        {
            Id = Guid.NewGuid(),
            FirstName = "Joe",
            LastName = "Doe",
            DisplayName = "Joe Doe",
            Phone = "+573001234567",
            Email = UniqueEmail("joe"),
            DocumentNumber = "1023456781",
            DocumentType = CitizenshipCard,
            IsActive = true
        };

        var json = JsonSerializer.Serialize(data);

        var content = new StringContent(json, Encoding.UTF8, "application/json");

        var response = await this.RequestAsync("http://localhost/api/User", content, HttpMethod.Post);

        var user = await this.GetRecordAsync(data.Id);

        Assert.NotNull(response);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        Assert.Equal(data.Id, user.Id);
        Assert.Equal(data.FirstName, user.FirstName);
        Assert.Equal(data.LastName, user.LastName);
        Assert.Equal(data.Email, user.Email);
        Assert.Equal(data.Phone, user.Phone);
        Assert.Equal(data.DisplayName, user.DisplayName);
    }

    [Fact]
    public async Task UpdateUser_ReturnNoContent()
    {
        var userCreated = await this.CreateUserAsync();

        var data = new UpdateUserDto()
        {
            Id = userCreated.Id,
            DisplayName = "Bart Simpson",
            FirstName = "Bart",
            LastName = "Simpson",
            Phone = "+573001234500",
            Email = UniqueEmail("bart"),
            DocumentNumber = "1023456782",
            DocumentType = CitizenshipCard,
            IsActive = true,
        };

        var json = JsonSerializer.Serialize(data);

        var content = new StringContent(json, Encoding.UTF8, "application/json");

        var response = await this.RequestAsync($"http://localhost/api/User/{userCreated.Id}", content, HttpMethod.Put);

        var user = await this.GetRecordAsync(data.Id);

        Assert.NotNull(response);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        Assert.Equal(data.Id, user.Id);
        Assert.Equal(data.FirstName, user.FirstName);
        Assert.Equal(data.LastName, user.LastName);
        Assert.Equal(data.Email, user.Email);
        Assert.Equal(data.Phone, user.Phone);
        Assert.Equal(data.DisplayName, user.DisplayName);
    }

    [Fact]
    public async Task AddTenant_ReturnNoContent()
    {
        var userCreated = await this.CreateUserAsync();

        var data = new AddTenantDto()
        {
            UserId = userCreated.Id,
            Tenant = new TenantDto()
            {
                Id = Guid.NewGuid(),
                Name = "Tenant 1",
            }
        };

        var json = JsonSerializer.Serialize(data);

        var content = new StringContent(json, Encoding.UTF8, "application/json");

        var response = await this.RequestAsync($"http://localhost/api/User/{userCreated.Id}/tenant", content, HttpMethod.Post);

        var user = await this.GetRecordAsync(data.UserId);

        Assert.NotNull(response);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        Assert.Equal(userCreated.Id, user.Id);
        Assert.Equal(userCreated.FirstName, userCreated.FirstName);
        Assert.Equal(userCreated.LastName, user.LastName);
        Assert.Equal(userCreated.Email, user.Email);
        Assert.Equal(userCreated.Phone, user.Phone);
        Assert.Equal(userCreated.DisplayName, user.DisplayName);

        Assert.Contains(user.Tenants, x => x.Id == data.Tenant.Id && x.Name == data.Tenant.Name);
    }


    [Fact]
    public async Task RemoveTenant_ReturnNoContent()
    {
        var userCreated = await this.CreateUserAsync();

        var data = new AddTenantDto()
        {
            UserId = userCreated.Id,
            Tenant = new TenantDto()
            {
                Id = Guid.NewGuid(),
                Name = "Tenant 1",
            }
        };

        var json = JsonSerializer.Serialize(data);

        var content = new StringContent(json, Encoding.UTF8, "application/json");

        var responseAddTenant = await this.RequestAsync($"http://localhost/api/User/{userCreated.Id}/tenant", content, HttpMethod.Post);

        Assert.NotNull(responseAddTenant);
        Assert.Equal(HttpStatusCode.NoContent, responseAddTenant.StatusCode);

        var response = await this.RequestAsync($"http://localhost/api/User/{userCreated.Id}/tenant/{data.Tenant.Id}", content, HttpMethod.Delete);

        var user = await this.GetRecordAsync(data.UserId);

        Assert.NotNull(response);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        Assert.Equal(userCreated.Id, user.Id);
        Assert.Equal(userCreated.FirstName, user.FirstName);
        Assert.Equal(userCreated.LastName, user.LastName);
        Assert.Equal(userCreated.Email, user.Email);
        Assert.Equal(userCreated.Phone, user.Phone);
        Assert.Equal(userCreated.DisplayName, user.DisplayName);

        Assert.Empty(user.Tenants);
    }


    [Fact]
    public async Task AddRole_ReturnNoContent()
    {
        var userCreated = await this.CreateUserAsync();

        // The residential complex goes first: a role hangs from it, so giving one to a user who belongs to none
        // would be giving them a role nowhere.
        await this.AddTenantAsync(userCreated.Id);

        var data = new AddRoleDto
        {
            Id = userCreated.Id,
            TenantId = Copropiedad,
            Role = Administrador
        };

        var json = JsonSerializer.Serialize(data);

        var content = new StringContent(json, Encoding.UTF8, "application/json");

        var response = await this.RequestAsync($"http://localhost/api/User/{userCreated.Id}/role", content, HttpMethod.Post);

        var user = await this.GetRecordAsync(data.Id);

        Assert.NotNull(response);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        Assert.Equal(userCreated.Id, user.Id);
        Assert.Equal(userCreated.FirstName, user.FirstName);
        Assert.Equal(userCreated.LastName, user.LastName);
        Assert.Equal(userCreated.Email, user.Email);
        Assert.Equal(userCreated.Phone, user.Phone);
        Assert.Equal(userCreated.DisplayName, user.DisplayName);

        // The role lives inside its residential complex, not at the root of the user.
        Assert.Contains(Administrador, user.Tenants.Single(x => x.Id == Copropiedad).Roles);
        Assert.Empty(user.Roles);
    }


    [Fact]
    public async Task RemoveRole_ReturnNoContent()
    {
        var userCreated = await this.CreateUserAsync();

        await this.AddTenantAsync(userCreated.Id);

        // A second role keeps the user in the complex: removing the last one would take them out of it.
        await this.AddRoleAsync(userCreated.Id, Administrador);
        await this.AddRoleAsync(userCreated.Id, Owner);

        var response = await this.RequestAsync($"http://localhost/api/User/{userCreated.Id}/role/{Administrador}/tenant/{Copropiedad}", null, HttpMethod.Delete);

        var user = await this.GetRecordAsync(userCreated.Id);

        Assert.NotNull(response);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        Assert.Equal(userCreated.Id, user.Id);
        Assert.Equal(userCreated.FirstName, user.FirstName);
        Assert.Equal(userCreated.LastName, user.LastName);
        Assert.Equal(userCreated.Email, user.Email);
        Assert.Equal(userCreated.Phone, user.Phone);
        Assert.Equal(userCreated.DisplayName, user.DisplayName);

        var roles = user.Tenants.Single(x => x.Id == Copropiedad).Roles;

        Assert.DoesNotContain(Administrador, roles);
        Assert.Contains(Owner, roles);
    }

    [Fact]
    public async Task AddRole_PlatformAdministratorRoleWithoutHavingIt_Returns403()
    {
        var userCreated = await this.CreateUserAsync();

        await this.AddTenantAsync(userCreated.Id);

        var data = new AddRoleDto { Id = userCreated.Id, TenantId = Copropiedad, Role = PlatformAdministrator };

        var response = await this.SendAsync($"http://localhost/api/User/{userCreated.Id}/role", new StringContent(JsonSerializer.Serialize(data), Encoding.UTF8, "application/json"), HttpMethod.Post, "es");

        await AssertForbiddenAsync(response);

        var user = await this.GetRecordAsync(userCreated.Id);

        Assert.Empty(user.Tenants.Single(x => x.Id == Copropiedad).Roles);
    }

    [Fact]
    public async Task RemoveRole_PlatformAdministratorRoleWithoutHavingIt_Returns403()
    {
        var userCreated = await this.CreateUserAsync();

        var response = await this.SendAsync($"http://localhost/api/User/{userCreated.Id}/role/{PlatformAdministrator}/tenant/{Copropiedad}", null, HttpMethod.Delete, "es");

        await AssertForbiddenAsync(response);
    }

    [Theory]
    [InlineData("DELETE", "")]
    [InlineData("PUT", "")]
    [InlineData("PATCH", "/contact")]
    [InlineData("PATCH", "/job")]
    [InlineData("PUT", "/profile")]
    [InlineData("PATCH", "/picture")]
    [InlineData("POST", "/tenant")]
    [InlineData("DELETE", "/tenant/20d2459d-674e-476e-adb4-dcb0f7a224fa")]
    [InlineData("POST", "/role")]
    [InlineData("DELETE", "/role/7c0e9a51-2f4d-4b8e-a6c3-5d1f8e2b9a04/tenant/20d2459d-674e-476e-adb4-dcb0f7a224fa")]
    public async Task Write_AccountOfAPlatformAdministratorWithoutBeingOne_Returns403(string method, string path)
    {
        var id = await this.StorePlatformAdministratorAsync();

        var contact = Domain.ValueObjects.ContactInfo.Create("123 Main St", "City", "State", "Country", "12345", "123-456-7890", ["fake@fake.com"]);
        var job = Domain.ValueObjects.JobInfo.Create("Engineer", "TechCorp", "IT", "12345", "Full-Time", SystemClock.Instance.GetCurrentInstant(), "HQ");

        object? body = path switch
        {
            "" when method == "PUT" => new UpdateUserDto { Id = id, FirstName = "Bart", LastName = "Simpson", DisplayName = "Bart", Email = UniqueEmail("bart"), Phone = "+573001234500", DocumentNumber = "1023456782", DocumentType = CitizenshipCard, IsActive = false },
            "/contact" => new UpdateContactDto { Id = id, Address = "123 Main St", City = "City", State = "State", Country = "Country", PostalCode = "12345", Phone = "123-456-7890", Email = ["fake@fake.com"] },
            "/job" => new UpdateJobDto { Id = id, JobTitle = "Engineer", CompanyName = "TechCorp", Department = "IT", EmployeeId = "1", EmployeeType = "Full-Time", EmployHireDate = SystemClock.Instance.GetCurrentInstant(), OfficeLocation = "HQ" },
            "/profile" => new UpdateProfileDto { Id = id, FirstName = "Bart", LastName = "Simpson", DisplayName = "Bart", Email = UniqueEmail("bart"), Phone = "+573001234500", DocumentNumber = "1023456782", DocumentType = CitizenshipCard, IsActive = false, Contact = contact, Job = job },
            "/picture" => new UpdatePictureDto { UserId = id, FileId = Guid.NewGuid(), Name = "picture.png", Target = "users" },
            "/tenant" => new AddTenantDto { UserId = id, Tenant = new TenantDto { Id = Guid.NewGuid(), Name = "Other" } },
            "/role" => new AddRoleDto { Id = id, TenantId = Copropiedad, Role = Administrador },
            _ => null
        };

        var content = body is null ? null : new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");

        var response = await this.SendAsync($"http://localhost/api/User/{id}{path}", content, new HttpMethod(method), "es");
        var answer = await response.Content.ReadAsStringAsync();

        Assert.True(response.StatusCode == HttpStatusCode.Forbidden, $"{(int)response.StatusCode}: {answer}");
        Assert.Contains("\"error_code\":\"209\"", answer);
        Assert.Contains("Solo un administrador de la plataforma puede cambiar esta cuenta.", answer);

        var user = await this.GetRecordAsync(id);

        Assert.True(user.IsActive);
        Assert.Equal("Joe", user.FirstName);
        Assert.Equal([Owner], Assert.Single(user.Tenants).Roles);
    }

    /// <summary>
    /// Stores the account directly: so the test does not depend on the operation that gives the role.
    /// </summary>
    private async Task<Guid> StorePlatformAdministratorAsync()
    {
        var aggregate = UserAggregate.Create(Guid.NewGuid(), "Joe", "Doe", UniqueEmail("joe"), "+573001234567", "Joe Doe", "1023456781", CitizenshipCard, true, Domain.ValueObjects.DocumentCheckDigitRules.None);

        aggregate.AddTenant(Copropiedad, "Malpelo XXI", aggregate.Id);
        aggregate.AddRole(Copropiedad, Owner, aggregate.Id);

        typeof(UserAggregate).GetProperty(nameof(UserAggregate.Roles))!.SetValue(aggregate, new[] { PlatformAdministrator.ToString() });

        await this.Services.GetRequiredService<IUserRepository>().CreateAsync(aggregate, CancellationToken.None);

        return aggregate.Id;
    }

    private static async Task AssertForbiddenAsync(HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Contains("\"error_code\":\"208\"", body);
        Assert.Contains("Solo un administrador de la plataforma puede dar o quitar este rol.", body);
    }

    [Fact]
    public async Task RemoveRole_LastRoleOfTheUser_DeletesTheUser()
    {
        var userCreated = await this.CreateUserAsync();

        await this.AddTenantAsync(userCreated.Id);

        await this.AddRoleAsync(userCreated.Id, Administrador);

        var response = await this.RequestAsync($"http://localhost/api/User/{userCreated.Id}/role/{Administrador}/tenant/{Copropiedad}", null, HttpMethod.Delete);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        // Without any complex or platform role left, the user is deleted.
        var lookup = await this.SendAsync($"http://localhost/api/User/{userCreated.Id}", null, HttpMethod.Get);

        Assert.Equal(HttpStatusCode.BadRequest, lookup.StatusCode);
        Assert.Contains("\"error_code\":\"203\"", await lookup.Content.ReadAsStringAsync());
    }


    [Fact]
    public async Task UpdateContact_ReturnNoContent()
    {
        var userCreated = await this.CreateUserAsync();

        var data = new UpdateContactDto
        {
            Id = userCreated.Id,
            Address = "123 Main St",
            City = "Sample City",
            State = "Sample State",
            Country = "Sample Country",
            PostalCode = "12345",
            Phone = "123-456-7890",
            Email = ["fake@fake.com"]
        };

        var json = JsonSerializer.Serialize(data);

        var content = new StringContent(json, Encoding.UTF8, "application/json");

        var response = await this.RequestAsync($"http://localhost/api/User/{userCreated.Id}/contact", content, HttpMethod.Patch);

        var user = await this.GetRecordAsync(data.Id);

        Assert.NotNull(response);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        Assert.Equal(userCreated.Id, user.Id);
        Assert.Equal(userCreated.FirstName, user.FirstName);
        Assert.Equal(userCreated.LastName, user.LastName);
        Assert.Equal(userCreated.Email, user.Email);
        Assert.Equal(userCreated.Phone, user.Phone);
        Assert.Equal(userCreated.DisplayName, user.DisplayName);

        Assert.Equal(data.Id, user.Id);
        Assert.Equal(data.Address, user.Contact.Address);
        Assert.Equal(data.City, user.Contact.City);
        Assert.Equal(data.State, user.Contact.State);
        Assert.Equal(data.Country, user.Contact.Country);
        Assert.Equal(data.PostalCode, user.Contact.PostalCode);
        Assert.Equal(data.Phone, user.Contact.Phone);
        Assert.Equal(data.Email, user.Contact.Email);
    }


    [Fact]
    public async Task UpdateJob_ReturnNoContent()
    {
        var userCreated = await this.CreateUserAsync();

        var data = new UpdateJobDto
        {
            Id = userCreated.Id,
            JobTitle = "Software Engineer",
            CompanyName = "TechCorp",
            Department = "IT",
            EmployeeId = "12345",
            EmployeeType = "Full-Time",
            EmployHireDate = SystemClock.Instance.GetCurrentInstant(),
            OfficeLocation = "HQ"
        };

        var json = JsonSerializer.Serialize(data);

        var content = new StringContent(json, Encoding.UTF8, "application/json");

        var response = await this.RequestAsync($"http://localhost/api/User/{userCreated.Id}/job", content, HttpMethod.Patch);

        var user = await this.GetRecordAsync(data.Id);

        Assert.NotNull(response);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        Assert.Equal(userCreated.Id, user.Id);
        Assert.Equal(userCreated.FirstName, userCreated.FirstName);
        Assert.Equal(userCreated.LastName, user.LastName);
        Assert.Equal(userCreated.Email, user.Email);
        Assert.Equal(userCreated.Phone, user.Phone);
        Assert.Equal(userCreated.DisplayName, user.DisplayName);

        Assert.Equal(data.Id, user.Id);
        Assert.Equal(data.JobTitle, user.Job.JobTitle);
        Assert.Equal(data.CompanyName, user.Job.CompanyName);
        Assert.Equal(data.Department, user.Job.Department);
        Assert.Equal(data.EmployeeId, user.Job.EmployeeId);
        Assert.Equal(data.EmployeeType, user.Job.EmployeeType);
        Assert.Equal(data.EmployHireDate.ToString(), user.Job.EmployHireDate.ToString());
        Assert.Equal(data.OfficeLocation, user.Job.OfficeLocation);
    }


    [Fact]
    public async Task UpdateProfile_ReturnNoContent()
    {
        var userCreated = await this.CreateUserAsync();


        var dataContact = Domain.ValueObjects.ContactInfo.Create(
            "123 Main St",
            "Sample City",
            "Sample State",
            "Sample Country",
            "12345",
            "123-456-7890",
            ["fake@fake.com"]);

        var dataJob = Domain.ValueObjects.JobInfo.Create(
            "Software Engineer",
            "TechCorp",
            "IT",
            "12345",
            "Full-Time",
            SystemClock.Instance.GetCurrentInstant(),
            "HQ"
        );

        var data = new UpdateProfileDto()
        {
            Id = userCreated.Id,
            DisplayName = "Bart Simpson",
            FirstName = "Bart",
            LastName = "Simpson",
            Phone = "+573001234500",
            Email = UniqueEmail("bart"),
            DocumentNumber = "1023456782",
            DocumentType = CitizenshipCard,
            IsActive = true,
            Contact = dataContact,
            Job = dataJob
        };

        var json = JsonSerializer.Serialize(data);

        var content = new StringContent(json, Encoding.UTF8, "application/json");

        var response = await this.RequestAsync($"http://localhost/api/User/{userCreated.Id}/profile", content, HttpMethod.Put);

        var user = await this.GetRecordAsync(data.Id);

        Assert.NotNull(response);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        Assert.Equal(data.Id, user.Id);
        Assert.Equal(data.FirstName, user.FirstName);
        Assert.Equal(data.LastName, user.LastName);
        Assert.Equal(data.Email, user.Email);
        Assert.Equal(data.Phone, user.Phone);
        Assert.Equal(data.DisplayName, user.DisplayName);
        
        Assert.Equal(dataContact.Address, user.Contact.Address);
        Assert.Equal(dataContact.City, user.Contact.City);
        Assert.Equal(dataContact.State, user.Contact.State);
        Assert.Equal(dataContact.Country, user.Contact.Country);
        Assert.Equal(dataContact.PostalCode, user.Contact.PostalCode);
        Assert.Equal(dataContact.Phone, user.Contact.Phone);
        Assert.Equal(dataContact.Email, user.Contact.Email);

        Assert.Equal(dataJob.JobTitle, user.Job.JobTitle);
        Assert.Equal(dataJob.CompanyName, user.Job.CompanyName);
        Assert.Equal(dataJob.Department, user.Job.Department);
        Assert.Equal(dataJob.EmployeeId, user.Job.EmployeeId);
        Assert.Equal(dataJob.EmployeeType, user.Job.EmployeeType);
        Assert.Equal(dataJob.EmployHireDate.ToString(), user.Job.EmployHireDate.ToString());
        Assert.Equal(dataJob.OfficeLocation, user.Job.OfficeLocation);
    }

    [Fact]
    public async Task DeleteUser_ReturnNoContent()
    {
        var UserCreated = await this.CreateUserAsync();

        var response = await this.RequestAsync($"http://localhost/api/User/{UserCreated.Id}", null, HttpMethod.Delete);

        Assert.NotNull(response);
        Assert.True(response.IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    private async Task<CreateUserDto> CreateUserAsync()
    {
        var data = new CreateUserDto()
        {
            Id = Guid.NewGuid(),
            FirstName = "Joe",
            LastName = "Doe",
            DisplayName = "Joe Doe",
            Phone = "+573001234567",
            Email = UniqueEmail("joe"),
            DocumentNumber = "1023456781",
            DocumentType = CitizenshipCard,
            IsActive = true
        };

        var json = JsonSerializer.Serialize(data);

        var content = new StringContent(json, Encoding.UTF8, "application/json");

        await this.RequestAsync("http://localhost/api/User", content, HttpMethod.Post);

        return data;
    }

    private async Task<UserDto> GetRecordAsync(Guid id)
    {
        var response = await this.RequestAsync($"http://localhost/api/User/{id}", null, HttpMethod.Get);

        var json = await response.Content.ReadAsStringAsync();

        return JsonSerializer.Deserialize<UserDto>(json)!;
    }

    private static readonly Domain.ValueObjects.DocumentType CitizenshipCard = new(Guid.Parse("4f6d2c1e-8a3b-4e5f-9c7d-1a2b3c4d5e6f"), "Cédula de Ciudadanía", "CC");

    /// <summary>
    /// Every user needs an email of their own: the service rejects a second account with the same address.
    /// </summary>
    private static string UniqueEmail(string name) => $"{name}.{Guid.NewGuid():N}@fake.com";

    private static readonly Guid Copropiedad = Guid.Parse("20d2459d-674e-476e-adb4-dcb0f7a224fa");
    private static readonly Guid Administrador = Guid.Parse("1a43656c-f457-4695-8bfd-903be4b66097");
    private static readonly Guid PlatformAdministrator = Guid.Parse("20000000-0000-0000-0000-000000000010");
    private static readonly Guid Owner = Guid.Parse("7c0e9a51-2f4d-4b8e-a6c3-5d1f8e2b9a04");

    /// <summary>
    /// Adds the user to the residential complex of the context. Without it no role can be given to them.
    /// </summary>
    private async Task AddTenantAsync(Guid userId)
    {
        var data = new AddTenantDto()
        {
            UserId = userId,
            Tenant = new TenantDto() { Id = Copropiedad, Name = "Malpelo XXI" }
        };

        var json = JsonSerializer.Serialize(data);

        var content = new StringContent(json, Encoding.UTF8, "application/json");

        await this.RequestAsync($"http://localhost/api/User/{userId}/tenant", content, HttpMethod.Post);
    }

    private async Task AddRoleAsync(Guid userId, Guid role)
    {
        var data = new AddRoleDto { Id = userId, TenantId = Copropiedad, Role = role };

        var content = new StringContent(JsonSerializer.Serialize(data), Encoding.UTF8, "application/json");

        await this.RequestAsync($"http://localhost/api/User/{userId}/role", content, HttpMethod.Post);
    }

    private async Task<HttpResponseMessage> RequestAsync(string uri, HttpContent? content, HttpMethod method)
    {
        var response = await this.SendAsync(uri, content, method);

        if (!response.IsSuccessStatusCode)
        {
            var data = await response.Content.ReadAsStringAsync();
            throw new Exception($"{method} {uri} returned {(int)response.StatusCode}: {data}");
        }

        return response;
    }

    private Task<HttpResponseMessage> SendAsync(string uri, HttpContent? content, HttpMethod method, string? language = null)
    {
        var httpRequestMessage = new HttpRequestMessage()
        {
            RequestUri = new Uri(uri),
            Content = content,
            Method = method
        };
        httpRequestMessage.Headers.Authorization = new AuthenticationHeaderValue("TestAuth");

        // Roles hang from a residential complex, so the context has to carry one: without this header the command is
        // rejected for an empty tenant.
        httpRequestMessage.Headers.Add("X-Tenant", Copropiedad.ToString());

        if (language is not null)
        {
            httpRequestMessage.Headers.Add("Accept-Language", language);
        }

        return Client.SendAsync(httpRequestMessage);
    }

}
