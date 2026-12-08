FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY ["TecNM.Residency.csproj", "./"]
RUN dotnet restore "TecNM.Residency.csproj"

COPY . .
RUN dotnet publish "TecNM.Residency.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .

# Crear directorios de uploads y backups, e instalar postgresql-client-19 (PGDG) para pg_dump compatible con PostgreSQL 19
RUN apt-get update && apt-get install -y --no-install-recommends curl ca-certificates gnupg \
    && install -d -m 0755 /etc/apt/keyrings \
    && curl -fsSL https://www.postgresql.org/media/keys/ACCC4CF8.asc | gpg --dearmor -o /etc/apt/keyrings/postgresql.gpg \
    && echo "deb [signed-by=/etc/apt/keyrings/postgresql.gpg] https://apt.postgresql.org/pub/repos/apt noble-pgdg main" > /etc/apt/sources.list.d/pgdg.list \
    && apt-get update && DEBIAN_FRONTEND=noninteractive apt-get install -y --no-install-recommends postgresql-client-19 postgresql-19 \
    && rm -rf /var/lib/apt/lists/* \
    && mkdir -p /app/uploads/documents /app/backups

ENV PATH="/usr/lib/postgresql/19/bin:${PATH}"
ENV ASPNETCORE_URLS=http://+:5185
ENV ASPNETCORE_ENVIRONMENT=Production
EXPOSE 5185

ENTRYPOINT ["dotnet", "TecNM.Residency.dll"]
