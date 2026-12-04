# syntax=docker/dockerfile:1

# ---- Angular client ----
FROM node:20-alpine AS client
WORKDIR /client/client-app
COPY client-app/package.json ./
RUN npm install --no-audit --no-fund
COPY client-app/ ./
# angular.json writes to ../src/OrderManager.Api/wwwroot/browser
RUN npx ng build

# ---- .NET API ----
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
ARG VERSION=0.0.0-dev
WORKDIR /src
COPY src/OrderManager.Api/OrderManager.Api.csproj src/OrderManager.Api/
RUN dotnet restore src/OrderManager.Api/OrderManager.Api.csproj
COPY src/ src/
RUN dotnet publish src/OrderManager.Api/OrderManager.Api.csproj \
      -c Release -o /app/publish --no-restore \
      -p:Version=${VERSION} -p:UseAppHost=false
COPY --from=client /client/src/OrderManager.Api/wwwroot/browser/ /app/publish/wwwroot/

# ---- Runtime ----
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
ARG VERSION=0.0.0-dev
LABEL org.opencontainers.image.title="ordermanager-monolith" \
      org.opencontainers.image.version="${VERSION}" \
      org.opencontainers.image.source="https://github.com/codev-workshops/ordermanager-monolith" \
      org.opencontainers.image.licenses="MIT"
WORKDIR /app
COPY --from=build /app/publish ./
RUN mkdir -p /app/data && chown app:app /app/data
ENV ASPNETCORE_HTTP_PORTS=8080 \
    ConnectionStrings__DefaultConnection="Data Source=/app/data/ordermanager.db" \
    APP_VERSION=${VERSION}
VOLUME ["/app/data"]
EXPOSE 8080
USER app
ENTRYPOINT ["dotnet", "OrderManager.Api.dll"]
