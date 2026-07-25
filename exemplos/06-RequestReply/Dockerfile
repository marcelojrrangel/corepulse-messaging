FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY CorePulse.slnx Directory.Build.props Directory.Packages.props ./
COPY src/ src/
COPY exemplos/06-RequestReply/ exemplos/06-RequestReply/

RUN dotnet restore exemplos/06-RequestReply/06-RequestReply.csproj
RUN dotnet publish exemplos/06-RequestReply/06-RequestReply.csproj -c Release -f net10.0 -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_URLS=http://0.0.0.0:8080
ENTRYPOINT ["dotnet", "06-RequestReply.dll"]