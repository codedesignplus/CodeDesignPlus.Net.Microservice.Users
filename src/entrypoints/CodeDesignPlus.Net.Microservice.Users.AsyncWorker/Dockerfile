FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY ["nuget.config", "nuget.config"]
COPY ["src/domain/CodeDesignPlus.Net.Microservice.Users.Application/CodeDesignPlus.Net.Microservice.Users.Application.csproj", "domain/CodeDesignPlus.Net.Microservice.Users.Application/"]
COPY ["src/domain/CodeDesignPlus.Net.Microservice.Users.Domain/CodeDesignPlus.Net.Microservice.Users.Domain.csproj", "domain/CodeDesignPlus.Net.Microservice.Users.Domain/"]
COPY ["src/domain/CodeDesignPlus.Net.Microservice.Users.Infrastructure/CodeDesignPlus.Net.Microservice.Users.Infrastructure.csproj", "domain/CodeDesignPlus.Net.Microservice.Users.Infrastructure/"]
COPY ["src/entrypoints/CodeDesignPlus.Net.Microservice.Users.AsyncWorker/CodeDesignPlus.Net.Microservice.Users.AsyncWorker.csproj", "entrypoints/CodeDesignPlus.Net.Microservice.Users.AsyncWorker/"]
RUN dotnet restore "./entrypoints/CodeDesignPlus.Net.Microservice.Users.AsyncWorker/CodeDesignPlus.Net.Microservice.Users.AsyncWorker.csproj" /p:PublishReadyToRun=true
COPY ["src/domain/", "domain/"]
COPY ["src/entrypoints/CodeDesignPlus.Net.Microservice.Users.AsyncWorker/", "entrypoints/CodeDesignPlus.Net.Microservice.Users.AsyncWorker/"]

FROM build AS publish
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
RUN dotnet publish "./entrypoints/CodeDesignPlus.Net.Microservice.Users.AsyncWorker/CodeDesignPlus.Net.Microservice.Users.AsyncWorker.csproj" \
    -c "$BUILD_CONFIGURATION" \
    -o /app/publish \
    /p:UseAppHost=false \
    /p:PublishReadyToRun=true

FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine AS final
WORKDIR /app
EXPOSE 5002
# GC: valores por defecto de .NET salvo DATAS apagado (Kappali pendings/783). Las variables DOTNET_GC* se leen en
# hexadecimal: un porcentaje se escribe 0x46, nunca 70. Sin DATAS la memoria se queda estable bajo carga.
ENV DOTNET_RUNNING_IN_CONTAINER=true \
    DOTNET_GCDynamicAdaptationMode=0
USER app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "CodeDesignPlus.Net.Microservice.Users.AsyncWorker.dll"]
