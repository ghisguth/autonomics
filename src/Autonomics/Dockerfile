FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src

# Node.js for the SPA build (PublishRunVite runs npm ci + npm run build).
RUN curl -fsSL https://deb.nodesource.com/setup_22.x | bash - && \
    apt-get install -y nodejs

# Shared build configuration.
COPY ["Directory.Build.props", "."]
COPY ["Directory.Build.targets", "."]
COPY ["Directory.Build.rsp", "."]
COPY ["Directory.Packages.props", "."]
COPY ["global.json", "."]
COPY ["stylecop.json", "."]
COPY ["stylecop.ruleset", "."]
COPY [".editorconfig", "."]

# Every project the app references: Directory.Packages.props sets DisableTransitiveProjectReferences, so restore needs
# each .csproj on disk. A new reference of src/Autonomics means a new line here.
COPY ["src/Autonomics.Analytics/Autonomics.Analytics.csproj", "src/Autonomics.Analytics/"]
COPY ["src/Autonomics.Garmin/Autonomics.Garmin.csproj", "src/Autonomics.Garmin/"]
COPY ["src/Autonomics.Models/Autonomics.Models.csproj", "src/Autonomics.Models/"]
COPY ["src/Autonomics.ServiceDefaults/Autonomics.ServiceDefaults.csproj", "src/Autonomics.ServiceDefaults/"]
COPY ["src/Autonomics.Storage/Autonomics.Storage.csproj", "src/Autonomics.Storage/"]
COPY ["src/Autonomics/Autonomics.csproj", "src/Autonomics/"]
RUN dotnet restore "src/Autonomics/Autonomics.csproj"

# SPA dependencies in their own layer (cached until package-lock.json changes).
COPY ["src/Autonomics/ClientApp/package.json", "src/Autonomics/ClientApp/package-lock.json", "src/Autonomics/ClientApp/"]
RUN cd src/Autonomics/ClientApp && npm ci --no-audit --no-fund

COPY src/Autonomics.Analytics/ src/Autonomics.Analytics/
COPY src/Autonomics.Garmin/ src/Autonomics.Garmin/
COPY src/Autonomics.Models/ src/Autonomics.Models/
COPY src/Autonomics.ServiceDefaults/ src/Autonomics.ServiceDefaults/
COPY src/Autonomics.Storage/ src/Autonomics.Storage/
COPY src/Autonomics/ src/Autonomics/

WORKDIR "/src/src/Autonomics"
# The commit the image is built from (deploy.sh passes git rev-parse HEAD): the build has no .git, so Source Link
# cannot find it. Anything but 40 lowercase hex (unset, or skaffold's "<no value>") is ignored.
ARG SOURCE_REVISION=""
RUN REVISION_ARG=""; \
    if printf '%s' "$SOURCE_REVISION" | grep -Eq '^[0-9a-f]{40}$'; then REVISION_ARG="-p:SourceRevisionId=$SOURCE_REVISION"; fi; \
    dotnet publish "Autonomics.csproj" -c Release -o /app/publish /p:UseAppHost=false $REVISION_ARG

FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS final
WORKDIR /app
# Npgsql probes for libgssapi_krb5 on its first connection and prints a raw "Cannot load library" line when it is
# missing (harmless, but it reads like an error in the logs). LetUsCook's image also trusts a private root CA for
# calls to the production host's private services; Autonomics calls none, so that block is left out until it does.
RUN apt-get update && apt-get install -y --no-install-recommends libgssapi-krb5-2 ca-certificates && rm -rf /var/lib/apt/lists/*

COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "Autonomics.dll"]
