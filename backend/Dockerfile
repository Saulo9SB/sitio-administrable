# Imágenes para el backend: runtime de la API y herramienta de migraciones.
# Construir siempre con el contexto raíz del repositorio:
#   docker build -f backend/Dockerfile --target runtime .

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src/backend

# Copiar primero solo los archivos de configuración y los .csproj para aprovechar la caché.
COPY backend/global.json backend/Directory.Build.props backend/nuget.config ./
COPY backend/src/Sitio.Domain/Sitio.Domain.csproj src/Sitio.Domain/
COPY backend/src/Sitio.Application/Sitio.Application.csproj src/Sitio.Application/
COPY backend/src/Sitio.Infrastructure/Sitio.Infrastructure.csproj src/Sitio.Infrastructure/
COPY backend/src/Sitio.AdminApi/Sitio.AdminApi.csproj src/Sitio.AdminApi/

RUN dotnet restore src/Sitio.AdminApi/Sitio.AdminApi.csproj

COPY backend/src/ src/
RUN dotnet publish src/Sitio.AdminApi/Sitio.AdminApi.csproj -c Release -o /app/publish --no-restore

# Destino para aplicar migraciones a mano (perfil `setup` de compose.yaml).
# Copia el código dentro de la imagen: así no se arrastran bin/obj generados en Windows.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS migrate
WORKDIR /src/backend
COPY backend/ ./
RUN dotnet tool restore
ENTRYPOINT ["dotnet", "ef"]
CMD ["database", "update", "--project", "src/Sitio.Infrastructure", "--startup-project", "src/Sitio.AdminApi"]

# Imagen final de la API.
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime

# curl para el healthcheck del contenedor.
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*

WORKDIR /app
COPY --from=build /app/publish ./
RUN mkdir -p /app/.almacenamiento && chown -R app:app /app

# Solo HTTP en localhost: la cookie Secure funciona en localhost y no hay HSTS.
# En producción se termina TLS en el hosting (DEP-004), no aquí.
ENV ASPNETCORE_ENVIRONMENT=Development \
    ASPNETCORE_HTTP_PORTS=8080 \
    DOTNET_CLI_TELEMETRY_OPTOUT=1

USER app
EXPOSE 8080

HEALTHCHECK --interval=10s --timeout=3s --start-period=20s --retries=3 \
    CMD curl -fsS http://127.0.0.1:8080/health >/dev/null || exit 1

ENTRYPOINT ["dotnet", "Sitio.AdminApi.dll"]
