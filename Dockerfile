# syntax=docker/dockerfile:1

# Stage 1: build the Angular client. angular.json writes to
# ../src/OrderManager.Api/wwwroot, and the application builder adds a browser/ subfolder.
FROM node:20-alpine AS client
WORKDIR /app/client-app
COPY client-app/package*.json ./
RUN if [ -f package-lock.json ]; then npm ci; else npm install --no-audit --no-fund; fi
COPY client-app/ ./
RUN npm run build

# Stage 2: publish the API.
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /app
COPY src/OrderManager.Api/OrderManager.Api.csproj src/OrderManager.Api/
RUN dotnet restore src/OrderManager.Api/OrderManager.Api.csproj
COPY src/OrderManager.Api/ src/OrderManager.Api/
RUN dotnet publish src/OrderManager.Api/OrderManager.Api.csproj -c Release -o /out --no-restore /p:UseAppHost=false

# Stage 3: runtime. Program.cs serves wwwroot via UseStaticFiles + MapFallbackToFile("index.html").
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app
COPY --from=build /out ./
COPY --from=client /app/src/OrderManager.Api/wwwroot/browser/ ./wwwroot/
RUN mkdir -p /app/data && chown app:app /app/data
ENV ASPNETCORE_HTTP_PORTS=8080 \
    ConnectionStrings__DefaultConnection="Data Source=/app/data/ordermanager.db"
VOLUME /app/data
EXPOSE 8080
USER app
ENTRYPOINT ["dotnet", "OrderManager.Api.dll"]
