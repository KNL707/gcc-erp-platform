# Build context: IESEnterprisePlatform/ (solution root)
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY . .

RUN dotnet restore src/Presentation/IESEnterprise.Api/IESEnterprise.Api.csproj
RUN dotnet publish src/Presentation/IESEnterprise.Api/IESEnterprise.Api.csproj \
    -c Release -o /app /p:UseAppHost=false --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

# Non-root for better security defaults
RUN groupadd -r app && useradd -r -g app app
USER app

COPY --from=build /app .

ENV ASPNETCORE_URLS=http://+:8080
ENV ASPNETCORE_ENVIRONMENT=Production
EXPOSE 8080

ENTRYPOINT ["dotnet", "IESEnterprise.Api.dll"]
