# Multi-stage Dockerfile for ClubEventWeb

# Base runtime image
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
WORKDIR /app
EXPOSE 8080
EXPOSE 8081

# Create non-root user
RUN adduser --disabled-password --gecos "" appuser && chown -R appuser /app
USER appuser

# Build stage
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copy csproj and restore dependencies
COPY ["ClubEventWeb/ClubEventWeb.csproj", "ClubEventWeb/"]
RUN dotnet restore "ClubEventWeb/ClubEventWeb.csproj"

# Copy everything else and build
COPY . .
WORKDIR "/src/ClubEventWeb"
RUN dotnet publish -c Release -o /app/publish /p:UseAppHost=false

# Final stage
FROM base AS final
WORKDIR /app
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "ClubEventWeb.dll"]