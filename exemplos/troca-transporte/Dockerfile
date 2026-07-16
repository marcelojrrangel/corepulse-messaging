# ============================================================================
# Dockerfile para o exemplo troca-transporte
# ============================================================================
# Build em 2 estágios: SDK para compilar, ASPNET para runtime.
# ============================================================================

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copia arquivos de configuracao global
COPY Directory.Build.props Directory.Packages.props ./

# Copia codigo fonte (apenas o necessario)
COPY src/CorePulse.Abstractions/ src/CorePulse.Abstractions/
COPY src/CorePulse.Core/ src/CorePulse.Core/
COPY src/CorePulse.Transports.RabbitMQ/ src/CorePulse.Transports.RabbitMQ/
COPY src/CorePulse.Transports.Kafka/ src/CorePulse.Transports.Kafka/
COPY src/CorePulse.Transports.AzureServiceBus/ src/CorePulse.Transports.AzureServiceBus/
COPY exemplos/troca-transporte/ exemplos/troca-transporte/

RUN dotnet restore exemplos/troca-transporte/troca-transporte.csproj
RUN dotnet publish exemplos/troca-transporte/troca-transporte.csproj \
    -c Release -f net10.0 -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
ENTRYPOINT ["dotnet", "troca-transporte.dll"]
