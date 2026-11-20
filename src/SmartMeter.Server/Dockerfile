# syntax=docker/dockerfile:1

# The server's container definition. The broker runs in this process, so there is one
# image and one service - see ADR-005 in docs/architecture.md section 17.

# ---- build -------------------------------------------------------------------
FROM mcr.microsoft.com/dotnet/sdk:10.0.100 AS build
WORKDIR /source

# The pinned SDK, the shared build properties and central package versions all live at
# the repository root, so they have to be copied before restore can run.
COPY global.json Directory.Build.props Directory.Packages.props ./
COPY src/SmartMeter.Contracts/SmartMeter.Contracts.csproj src/SmartMeter.Contracts/
COPY src/SmartMeter.Server/SmartMeter.Server.csproj src/SmartMeter.Server/
RUN dotnet restore src/SmartMeter.Server/SmartMeter.Server.csproj

COPY src/SmartMeter.Contracts/ src/SmartMeter.Contracts/
COPY src/SmartMeter.Server/ src/SmartMeter.Server/
RUN dotnet publish src/SmartMeter.Server/SmartMeter.Server.csproj \
        --configuration Release \
        --no-restore \
        --output /app

# ---- runtime -----------------------------------------------------------------
# aspnet rather than runtime: the same image serves the /health endpoint that this
# piece adds, so the base image does not have to change again.
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app ./

# The address is not baked in. appsettings.json binds the loopback address for local
# development, and the compose file overrides it with Server__BindAddress=0.0.0.0,
# because a container bound to its own loopback cannot be reached from the host.
EXPOSE 5061
USER $APP_UID
ENTRYPOINT ["dotnet", "SmartMeter.Server.dll"]
