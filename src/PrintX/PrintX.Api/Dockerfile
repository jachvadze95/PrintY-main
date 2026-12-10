# PrintX.Api image, built and pushed by .github/workflows/images.yml (#109). Build context is the
# repository root: docker build -f src/PrintX/PrintX.Api/Dockerfile .
# The SDK and runtime follow global.json (SDK 10.0.x; SDK 10.0.405 ships runtime 10.0.16). Tags are
# pinned with their digest; Dependabot (docker) updates both.

FROM mcr.microsoft.com/dotnet/sdk:10.0.405-noble@sha256:aff8e56307cc2389d1b07d60a2d9512402361d445be6e24630e1edf89ae50bcd AS build
WORKDIR /repo
# Restore from the project files alone, so that layer is reused while no project or package changes.
COPY global.json Directory.Build.props Directory.Packages.props ./
COPY build/ build/
COPY --parents src/**/*.csproj ./
RUN dotnet restore src/PrintX/PrintX.Api/PrintX.Api.csproj
# .editorconfig sets analyzer severities (generated migrations); copied after restore, which ignores it.
COPY .editorconfig ./
COPY src/ src/
ARG SOURCE_REVISION=unknown
# The OpenAPI document is generated and checked by the CI build, not needed in the image.
RUN dotnet publish src/PrintX/PrintX.Api/PrintX.Api.csproj --no-restore -c Release -o /app \
    -p:OpenApiGenerateDocuments=false -p:SourceRevisionId=${SOURCE_REVISION}

# Runtime only: no SDK, no build tools. Listens on 8080 (ASPNETCORE_HTTP_PORTS in the base image).
# Every setting, connection string and secret comes from environment variables.
FROM mcr.microsoft.com/dotnet/aspnet:10.0.16-noble@sha256:e4f02c02f087efd118ac2d279306df7ef2c686945dd9e42e53a5666564830cd7
WORKDIR /app
COPY --from=build /app ./
USER $APP_UID
ENTRYPOINT ["dotnet", "PrintX.Api.dll"]
