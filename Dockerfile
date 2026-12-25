# ---- Build ----
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# Copy csproj trước để tận dụng layer cache của Docker
COPY SportsCenterManagement.sln ./
COPY src/SportsCenterManagement.API/SportsCenterManagement.API.csproj src/SportsCenterManagement.API/
COPY src/SportsCenterManagement.Application/SportsCenterManagement.Application.csproj src/SportsCenterManagement.Application/
COPY src/SportsCenterManagement.Domain/SportsCenterManagement.Domain.csproj src/SportsCenterManagement.Domain/
COPY src/SportsCenterManagement.Infrastructure/SportsCenterManagement.Infrastructure.csproj src/SportsCenterManagement.Infrastructure/
RUN dotnet restore src/SportsCenterManagement.API/SportsCenterManagement.API.csproj

COPY . .
# Bust cache khi source thay đổi
ARG CACHEBUST=1
RUN dotnet publish src/SportsCenterManagement.API/SportsCenterManagement.API.csproj \
    -c Release -o /app/publish /p:UseAppHost=false

# ---- Runtime ----
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app
ENV ASPNETCORE_ENVIRONMENT=Production
COPY --from=build /app/publish .
# Render injects $PORT; fall back to 8080 for local `docker run`.
EXPOSE 8080
ENTRYPOINT ["/bin/sh", "-c", "exec dotnet SportsCenterManagement.API.dll --urls http://+:$PORT"]
