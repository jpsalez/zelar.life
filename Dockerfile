# Uma imagem só: a API com o front compilado em wwwroot e o pacote de migrações ao lado.
# Versões fixadas: trocar aqui é uma decisão, não um acaso do dia da compilação.
FROM node:22.24-bookworm-slim AS site
WORKDIR /site
COPY frontend/package.json frontend/package-lock.json ./
RUN npm ci
COPY frontend/ ./
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:11.0.101 AS api
WORKDIR /source
COPY backend/ ./
RUN dotnet restore src/Zelar.Api
RUN dotnet publish src/Zelar.Api --configuration Release --no-restore --output /app
RUN dotnet tool restore \
    && dotnet ef migrations bundle --project src/Zelar.Api --configuration Release --output /app/migrate

FROM mcr.microsoft.com/dotnet/aspnet:11.0.1
# O curl é da verificação de saúde do compose.
RUN apt-get update \
    && apt-get install --yes --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/* \
    && mkdir -p /data/files /data/keys \
    && chown -R "$APP_UID" /data
WORKDIR /app
COPY --from=api /app ./
COPY --from=site /site/dist ./wwwroot
USER $APP_UID
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "Zelar.Api.dll"]
