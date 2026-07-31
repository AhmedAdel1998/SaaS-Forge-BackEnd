# Multi-stage build for SaaS Forge API
FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS base
USER $APP_UID
WORKDIR /app
EXPOSE 8080
EXPOSE 8081

FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src

# Copy solution and project files first for layer caching
COPY ["SaaSForge.sln", "."]
COPY ["API/SaaSForge.Api.csproj", "API/"]
COPY ["Application/SaaSForge.Application.csproj", "Application/"]
COPY ["Domain/SaaSForge.Domain.csproj", "Domain/"]
COPY ["Infrastructure/SaaSForge.Infrastructure.csproj", "Infrastructure/"]
COPY ["Persistence/SaaSForge.Persistence.csproj", "Persistence/"]
COPY ["Shared/SaaSForge.Shared.csproj", "Shared/"]

RUN dotnet restore "API/SaaSForge.Api.csproj"

COPY . .
WORKDIR "/src/API"
RUN dotnet build "SaaSForge.Api.csproj" -c $BUILD_CONFIGURATION -o /app/build

FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "SaaSForge.Api.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .

# Copy email templates
COPY --from=publish /app/publish/EmailTemplates ./EmailTemplates

HEALTHCHECK --interval=30s --timeout=5s --start-period=10s --retries=3 \
    CMD curl -f http://localhost:8080/health || exit 1

ENTRYPOINT ["dotnet", "SaaSForge.Api.dll"]