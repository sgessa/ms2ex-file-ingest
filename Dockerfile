# Build stage
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY src/*.csproj ./
RUN dotnet restore

COPY src/ ./
RUN dotnet publish -c Release -o /app \
    -p:UseAppHost=false

# Runtime stage
FROM mcr.microsoft.com/dotnet/runtime:8.0 AS final
WORKDIR /app

COPY --from=build /app .

# The Tadeucci m2d parser memory-maps client archives with read-write access,
# so the process must be able to open the mounted files O_RDWR.
USER root

ENTRYPOINT ["dotnet", "ms2ex-file-ingest.dll"]
