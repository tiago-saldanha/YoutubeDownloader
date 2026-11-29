FROM node:24.19.0-bookworm-slim AS frontend
WORKDIR /src/frontend
COPY frontend/package.json frontend/package-lock.json ./
RUN npm ci --no-audit --no-fund
COPY frontend/ ./
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0.404-noble AS build
WORKDIR /src
COPY YoutubeDownloader.Domain/YoutubeDownloader.Domain.csproj YoutubeDownloader.Domain/
COPY YoutubeDownloader.Application/YoutubeDownloader.Application.csproj YoutubeDownloader.Application/
COPY YoutubeDownloader.Infrastructure/YoutubeDownloader.Infrastructure.csproj YoutubeDownloader.Infrastructure/
COPY YoutubeDownloader.SharedUI/YoutubeDownloader.SharedUI.csproj YoutubeDownloader.SharedUI/
COPY YoutubeDownloader.Web/YoutubeDownloader.Web.csproj YoutubeDownloader.Web/
RUN dotnet restore YoutubeDownloader.Web/YoutubeDownloader.Web.csproj

COPY YoutubeDownloader.Domain/ YoutubeDownloader.Domain/
COPY YoutubeDownloader.Application/ YoutubeDownloader.Application/
COPY YoutubeDownloader.Infrastructure/ YoutubeDownloader.Infrastructure/
COPY YoutubeDownloader.SharedUI/ YoutubeDownloader.SharedUI/
COPY YoutubeDownloader.Web/ YoutubeDownloader.Web/
COPY --from=frontend /src/YoutubeDownloader.Web/wwwroot/client/ YoutubeDownloader.Web/wwwroot/client/
RUN dotnet publish YoutubeDownloader.Web/YoutubeDownloader.Web.csproj -c Release --no-restore -p:UseAppHost=false -o /out

FROM mcr.microsoft.com/dotnet/aspnet:10.0.15-noble AS runtime
ARG UBUNTU_SNAPSHOT=20261126T000000Z
RUN apt-get update --snapshot "${UBUNTU_SNAPSHOT}" \
    && apt-get install --yes --no-install-recommends --snapshot "${UBUNTU_SNAPSHOT}" ffmpeg curl \
    && rm -rf /var/lib/apt/lists/* \
    && install -d -m 0700 -o app -g app /data/downloads /data/keys

WORKDIR /app
COPY --from=build /out/ ./
ENV ASPNETCORE_HTTP_PORTS=8080 \
    Downloads__Root=/data/downloads \
    DataProtection__KeyDirectory=/data/keys \
    Ffmpeg__Path=/usr/bin/ffmpeg
USER app
EXPOSE 8080
HEALTHCHECK --interval=15s --timeout=3s --start-period=10s CMD curl --fail --silent --show-error -H "Host: ${AllowedHosts:-localhost}" http://127.0.0.1:8080/healthz
ENTRYPOINT ["dotnet", "YoutubeDownloader.Web.dll"]
