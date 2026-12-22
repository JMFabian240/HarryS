# Production multi-stage image for Harry'S API (.NET 10 LTS on Alpine)
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY Directory.Build.props Directory.Packages.props Harrys.slnx ./
COPY src/Harrys.Api/Harrys.Api.csproj src/Harrys.Api/
COPY src/Harrys.Api/packages.lock.json src/Harrys.Api/
RUN dotnet restore --locked-mode src/Harrys.Api/Harrys.Api.csproj

COPY src/Harrys.Api/ src/Harrys.Api/
RUN dotnet publish src/Harrys.Api/Harrys.Api.csproj \
    --no-restore \
    -c Release \
    -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine AS runtime
RUN apk add --no-cache tzdata \
    && mkdir -p /app/media /app/keys \
    && chown -R app:app /app

ENV TZ=America/Mexico_City \
    ASPNETCORE_HTTP_PORTS=8080 \
    ASPNETCORE_ENVIRONMENT=Production

WORKDIR /app
COPY --from=build /app/publish .
USER app

EXPOSE 8080
HEALTHCHECK --interval=30s --timeout=5s --start-period=15s --retries=3 \
    CMD wget -qO- http://127.0.0.1:8080/api/v1/health || exit 1

ENTRYPOINT ["dotnet", "Harrys.Api.dll"]
