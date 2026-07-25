FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY CorePulse.slnx Directory.Build.props Directory.Packages.props ./
COPY src/ src/
COPY exemplos/04-Resiliencia/ exemplos/04-Resiliencia/

RUN dotnet restore exemplos/04-Resiliencia/04-Resiliencia.csproj
RUN dotnet publish exemplos/04-Resiliencia/04-Resiliencia.csproj -c Release -f net10.0 -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_URLS=http://0.0.0.0:8080
ENTRYPOINT ["dotnet", "04-Resiliencia.dll"]