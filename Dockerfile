# Multi-stage Dockerfile for Consumer Complaint and Product Feedback Portal (.NET 10)
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copy solution and project files for layer-cached restore
COPY ConsumerComplaintPortal.slnx ./
COPY src/ConsumerComplaint.Domain/ConsumerComplaint.Domain.csproj src/ConsumerComplaint.Domain/
COPY src/ConsumerComplaint.Application/ConsumerComplaint.Application.csproj src/ConsumerComplaint.Application/
COPY src/ConsumerComplaint.Infrastructure/ConsumerComplaint.Infrastructure.csproj src/ConsumerComplaint.Infrastructure/
COPY src/ConsumerComplaint.PostgresMigrations/ConsumerComplaint.PostgresMigrations.csproj src/ConsumerComplaint.PostgresMigrations/
COPY src/ConsumerComplaint.API/ConsumerComplaint.API.csproj src/ConsumerComplaint.API/
COPY src/ConsumerComplaint.Web/ConsumerComplaint.Web.csproj src/ConsumerComplaint.Web/

RUN dotnet restore src/ConsumerComplaint.Web/ConsumerComplaint.Web.csproj

# Copy full source and publish
COPY src/ src/
WORKDIR /src/src/ConsumerComplaint.Web
RUN dotnet publish ConsumerComplaint.Web.csproj -c Release -o /app/publish --no-restore

# Runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

# Create writable directory for uploads & DataProtection keys owned by non-root app user
RUN mkdir -p /app/App_Data/ComplaintUploads /app/App_Data/DataProtectionKeys \
    && chown -R app:app /app/App_Data

COPY --from=build /app/publish .

ENV ASPNETCORE_ENVIRONMENT=Production
ENV FileStorage__UploadRootPath=/app/App_Data/ComplaintUploads
ENV DataProtection__KeyDirectory=/app/App_Data/DataProtectionKeys

USER app

EXPOSE 8080

# Bind dynamically to Render's assigned PORT (defaults to 8080 locally)
ENTRYPOINT ["sh", "-c", "ASPNETCORE_URLS=http://0.0.0.0:${PORT:-8080} exec dotnet ConsumerComplaint.Web.dll"]
