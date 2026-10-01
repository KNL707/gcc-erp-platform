# Build context: IESEnterprisePlatform/ (solution root)
# NOTE: This is a LONG-RUNNING MassTransit worker (TenantProvisioningStarted),
# not a one-shot EF migration CLI. Keep it running alongside API.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY . .

RUN dotnet restore src/Platform/IESEnterprise.Platform.MigrationRunner/IESEnterprise.Platform.MigrationRunner.csproj
RUN dotnet publish src/Platform/IESEnterprise.Platform.MigrationRunner/IESEnterprise.Platform.MigrationRunner.csproj \
    -c Release -o /app /p:UseAppHost=false --no-restore

FROM mcr.microsoft.com/dotnet/runtime:10.0 AS final
WORKDIR /app

RUN groupadd -r app && useradd -r -g app app
USER app

COPY --from=build /app .

ENV DOTNET_ENVIRONMENT=Production

ENTRYPOINT ["dotnet", "IESEnterprise.Platform.MigrationRunner.dll"]
