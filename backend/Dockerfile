# Build stage
FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src

# Copy solution and project files
COPY POS.sln .
COPY src/POS.Api/POS.Api.csproj src/POS.Api/
COPY src/POS.Application/POS.Application.csproj src/POS.Application/
COPY src/POS.Core/POS.Core.csproj src/POS.Core/
COPY src/POS.Infrastructure/POS.Infrastructure.csproj src/POS.Infrastructure/
COPY src/POS.Shared/POS.Shared.csproj src/POS.Shared/
COPY src/POS.Application.Tests/POS.Application.Tests.csproj src/POS.Application.Tests/

# Restore dependencies
RUN dotnet restore POS.sln

# Copy all source files
COPY src/ ./src/

# Build and publish
WORKDIR /src/src/POS.Api
RUN dotnet build -c Release --no-restore
RUN dotnet publish -c Release --no-restore -o /app/publish

# Runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS runtime
WORKDIR /app

# Create non-root user
RUN groupadd -r appuser && useradd -r -g appuser appuser

# yt-dlp + ffmpeg + node (JS runtime for extractor challenges) + curl (healthcheck)
USER root
RUN apt-get update \
    && apt-get install -y --no-install-recommends \
        ca-certificates \
        curl \
        ffmpeg \
        nodejs \
        python3 \
    && curl -fsSL -o /usr/local/bin/yt-dlp \
        https://github.com/yt-dlp/yt-dlp/releases/latest/download/yt-dlp \
    && chmod a+rx /usr/local/bin/yt-dlp \
    && ln -sf /usr/bin/node /usr/local/bin/node \
    && rm -rf /var/lib/apt/lists/* \
    && mkdir -p /tmp/motivation-dl \
    && chown -R appuser:appuser /tmp/motivation-dl

# Copy published files
COPY --from=build /app/publish .

# Create logs directory
RUN mkdir -p /app/logs && chown -R appuser:appuser /app

# Switch to non-root user
USER appuser

# Expose ports
EXPOSE 5000
EXPOSE 5001

# Set environment variables
ENV ASPNETCORE_URLS=http://+:5000
ENV ASPNETCORE_ENVIRONMENT=Production
ENV PATH="/usr/local/bin:/usr/bin:${PATH}"

# Health check
HEALTHCHECK --interval=30s --timeout=3s --start-period=40s --retries=3 \
  CMD curl -f http://localhost:5000/api/health || exit 1

# Entry point
ENTRYPOINT ["dotnet", "POS.Api.dll"]
