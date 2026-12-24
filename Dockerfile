# Backend API only; the frontend is not part of this image.
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /repo
COPY src/ src/
RUN dotnet publish src/SportsCenterManagement.API/SportsCenterManagement.API.csproj -c Release -o /out

FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
COPY --from=build /out .
# Listen on the port Railway provides.
CMD ["sh", "-c", "ASPNETCORE_HTTP_PORTS=${PORT:-8080} exec dotnet SportsCenterManagement.API.dll"]
