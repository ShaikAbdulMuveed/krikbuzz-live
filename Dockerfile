FROM node:22-alpine AS frontend-build
WORKDIR /src/frontend
COPY frontend/package*.json ./
RUN npm ci
COPY frontend/ ./
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS backend-build
WORKDIR /src
COPY backend/Krikbuzz.Api/ ./backend/Krikbuzz.Api/
RUN dotnet publish ./backend/Krikbuzz.Api/Krikbuzz.Api.csproj \
    --configuration Release \
    --output /app/publish
COPY --from=frontend-build /src/frontend/dist/ /app/publish/wwwroot/

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=10000
EXPOSE 10000
COPY --from=backend-build /app/publish/ ./
ENTRYPOINT ["dotnet", "Krikbuzz.Api.dll"]
