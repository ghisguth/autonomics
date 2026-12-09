FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src

# Central package management and analyzer configuration (mirror the app Dockerfile's shared-config copy).
COPY ["Directory.Build.props", "."]
COPY ["Directory.Build.targets", "."]
COPY ["Directory.Build.rsp", "."]
COPY ["Directory.Packages.props", "."]
COPY ["global.json", "."]
COPY ["stylecop.json", "."]
COPY ["stylecop.ruleset", "."]
COPY [".editorconfig", "."]

COPY ["src/Autonomics.EndToEndTests/Autonomics.EndToEndTests.csproj", "src/Autonomics.EndToEndTests/"]
RUN dotnet restore "src/Autonomics.EndToEndTests/Autonomics.EndToEndTests.csproj"

ARG TARGETARCH
COPY src/Autonomics.EndToEndTests/ src/Autonomics.EndToEndTests/
WORKDIR "/src/src/Autonomics.EndToEndTests"
# Publish gathers every dependency into one folder for the target architecture.
RUN dotnet publish "Autonomics.EndToEndTests.csproj" -c Release -a $TARGETARCH -o /app/publish

FROM mcr.microsoft.com/dotnet/runtime:11.0 AS final
WORKDIR /app
COPY --from=build /app/publish .
COPY src/Autonomics.EndToEndTests/run-e2e.sh .

ENTRYPOINT ["/bin/bash", "run-e2e.sh"]
