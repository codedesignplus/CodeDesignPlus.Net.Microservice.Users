using CodeDesignPlus.Net.gRpc.Clients.Extensions;
using CodeDesignPlus.Net.Logger.Extensions;
using CodeDesignPlus.Net.Microservice.Commons.FluentValidation;
using CodeDesignPlus.Net.Microservice.Commons.HealthChecks;
using CodeDesignPlus.Net.Microservice.Commons.Mediation;
using CodeDesignPlus.Net.Mongo.Extensions;
using CodeDesignPlus.Net.Observability.Extensions;
using CodeDesignPlus.Net.RabbitMQ.Extensions;
using CodeDesignPlus.Net.ServiceBus.Extensions;
using CodeDesignPlus.Net.Redis.Cache.Extensions;
using CodeDesignPlus.Net.Redis.Extensions;
using CodeDesignPlus.Net.Security.Extensions;
using CodeDesignPlus.Net.Vault.Extensions;
using Mapster;
using OpenTelemetry.Trace;

var builder = WebApplication.CreateSlimBuilder(args);

Serilog.Debugging.SelfLog.Enable(Console.Error);

builder.Host.UseSerilog();

builder.Configuration.AddVault();

builder.Services.AddVault(builder.Configuration);
builder.Services.AddMongo<CodeDesignPlus.Net.Microservice.Users.Infrastructure.Startup>(builder.Configuration);
builder.Services.AddRedis(builder.Configuration);
builder.Services.AddRabbitMQ<Program>(builder.Configuration);
builder.Services.AddServiceBus<Program>(builder.Configuration);
builder.Services.AddSecurity(builder.Configuration);
builder.Services.AddCache(builder.Configuration);
builder.Services.AddMapster();
builder.Services.AddFluentValidation<CodeDesignPlus.Net.Microservice.Users.Application.Startup>();
builder.Services.AddMediator(options =>
{
    options.ServiceLifetime = ServiceLifetime.Scoped;
    options.Assemblies = [typeof(CodeDesignPlus.Net.Microservice.Users.Application.Startup)];
});
builder.Services.AddMediatorPipelines();
builder.Services.AddHealthChecks();
builder.Services.AddObservability(builder.Configuration, builder.Environment);
builder.Services.AddGrpcClients(builder.Configuration);

var app = builder.Build();

app.UseHealthChecks();

var home = app.MapGroup("/");

home.MapGet("/", () => "Ready");

await app.RunAsync();

public partial class Program
{
    protected Program() { }
}