# =============================================================================
# Auth API - Dockerfile
# =============================================================================
# Multi-stage build:
#   Stage 1 (build):  Use the .NET SDK image to restore packages and publish.
#   Stage 2 (runtime): Use the smaller ASP.NET runtime image for the final image.

# ---- Build stage ----
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copy the project file and restore dependencies first (better Docker layer caching)
COPY ["SBM.AuthApi.csproj", "."]
RUN dotnet restore "SBM.AuthApi.csproj"

# Copy the rest of the source code and publish
COPY . .
RUN dotnet publish "SBM.AuthApi.csproj" \
    --configuration Release \
    --output /app/publish

# ---- Runtime stage ----
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

# Copy published output from the build stage
COPY --from=build /app/publish .

# Expose the port the API listens on
EXPOSE 8080

# Set environment to production by default (override in docker-compose for dev)
ENV ASPNETCORE_ENVIRONMENT=Production

ENTRYPOINT ["dotnet", "SBM.AuthApi.dll"]
