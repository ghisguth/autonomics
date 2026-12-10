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

# The mock references no other project; add a line here for each one it gains (restore needs every .csproj on disk).
COPY ["tools/Autonomics.MockGarmin/Autonomics.MockGarmin.csproj", "tools/Autonomics.MockGarmin/"]
RUN dotnet restore "tools/Autonomics.MockGarmin/Autonomics.MockGarmin.csproj"

ARG TARGETARCH
COPY tools/Autonomics.MockGarmin/ tools/Autonomics.MockGarmin/
# The mock's data: the committed, scrubbed samples (the csproj links them into the output, zips included).
COPY resources/samples/garmin/ resources/samples/garmin/
WORKDIR "/src/tools/Autonomics.MockGarmin"
RUN dotnet publish "Autonomics.MockGarmin.csproj" -c Release -a $TARGETARCH -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS final
WORKDIR /app
COPY --from=build /app/publish .
# The aspnet image listens on 8080 (ASPNETCORE_HTTP_PORTS).
ENTRYPOINT ["dotnet", "Autonomics.MockGarmin.dll"]
