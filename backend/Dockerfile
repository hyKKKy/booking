# Backend (ASP.NET Core API) image. Build context is the backend/ folder:
#   docker build -t booking-api backend
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore first, so the package layer is cached until a csproj changes.
COPY src/booking/booking.csproj src/booking/
RUN dotnet restore src/booking/booking.csproj

COPY src/booking/ src/booking/
RUN dotnet publish src/booking/booking.csproj -c Release --no-restore -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .

# Never run as root; the base image provides the non-root "app" user.
USER $APP_UID
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

ENTRYPOINT ["dotnet", "booking.dll"]
