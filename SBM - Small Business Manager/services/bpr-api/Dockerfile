# BPR API Dockerfile
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY ["SBM.BprApi.csproj", "."]
RUN dotnet restore "SBM.BprApi.csproj"
COPY . .
RUN dotnet publish "SBM.BprApi.csproj" --configuration Release --output /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .
EXPOSE 8080
ENV ASPNETCORE_ENVIRONMENT=Production
ENTRYPOINT ["dotnet", "SBM.BprApi.dll"]
