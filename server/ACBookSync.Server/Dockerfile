# Dockerfile multi-stage: build SDK completo, immagine finale solo runtime ASP.NET Core.
# Il contesto di build atteso è la cartella server/ (vedi docker-compose.yml in root).

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# Copia solo i file di progetto per sfruttare la cache Docker sul layer di restore.
COPY ACBookSync.Core/*.csproj ACBookSync.Core/
COPY ACBookSync.Server/*.csproj ACBookSync.Server/
RUN dotnet restore ACBookSync.Server/ACBookSync.Server.csproj

COPY ACBookSync.Core/ ACBookSync.Core/
COPY ACBookSync.Server/ ACBookSync.Server/
RUN dotnet publish ACBookSync.Server/ACBookSync.Server.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
# curl serve solo per l'healthcheck definito in docker-compose.yml (l'immagine base non lo include).
RUN apt-get update && apt-get install -y --no-install-recommends curl && rm -rf /var/lib/apt/lists/*

WORKDIR /app
COPY --from=build /app/publish .

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

ENTRYPOINT ["dotnet", "ACBookSync.Server.dll"]
