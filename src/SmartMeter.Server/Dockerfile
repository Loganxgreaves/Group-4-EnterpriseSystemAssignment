# ---- build -------------------------------------------------------------------
FROM mcr.microsoft.com/dotnet/sdk:10.0.100 AS build
WORKDIR /source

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
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app ./

EXPOSE 5061
USER $APP_UID
ENTRYPOINT ["dotnet", "SmartMeter.Server.dll"]
