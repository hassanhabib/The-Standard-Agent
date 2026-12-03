# ---------------------------------------------------------------
# Copyright (c) Hassan Habib All rights reserved.
# Licensed under the The Standard Software License (TSSL)
# ---------------------------------------------------------------
# The agent host as an image: one agent per container, the agent named by the document mounted
# at /agent/agent.json, served on port 8080. Built from the repository root:
#
#   docker build -f Standard.Agents.Host/Dockerfile -t standard-agents-host .
#
# The compiler runs on the builder's own platform and publishes for the target's, so an arm64
# image (a Spark, a Mac, a Raspberry Pi) is built without emulating the whole SDK.
FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG TARGETARCH
WORKDIR /src

# The projects first, so a change to the sources does not throw the restore away.
COPY global.json NuGet.config Directory.Build.props ./
COPY Standard.Agents/Standard.Agents.csproj Standard.Agents/
COPY Standard.Agents.Host/Standard.Agents.Host.csproj Standard.Agents.Host/
RUN dotnet restore Standard.Agents.Host/Standard.Agents.Host.csproj -a $TARGETARCH

COPY Standard.Agents/ Standard.Agents/
COPY Standard.Agents.Host/ Standard.Agents.Host/
RUN dotnet publish Standard.Agents.Host/Standard.Agents.Host.csproj \
    --no-restore -f net10.0 -c Release -a $TARGETARCH -o /agent \
    && rm -f /agent/agent.example.json

FROM mcr.microsoft.com/dotnet/aspnet:10.0
ARG VERSION=dev
LABEL org.opencontainers.image.title="Standard.Agents.Host" \
      org.opencontainers.image.description="The Standard Agent as a service: one agent per container, composed from the document at /agent/agent.json." \
      org.opencontainers.image.source="https://github.com/hassanhabib/The-Standard-Agent" \
      org.opencontainers.image.licenses="LicenseRef-TSSL" \
      org.opencontainers.image.version="${VERSION}"

# The host reads agent.json beside itself, and the document's relative paths (skills, knowledge,
# an audit file) resolve from the working directory, so both are /agent. The folder belongs to
# the unprivileged user the image runs as, because an audit trail or a memory is written there.
COPY --from=build --chown=app:app /agent /agent
WORKDIR /agent
USER app

# Request-by-request framework logs drown the one line that matters, the run that failed and
# why; a deployment that wants them back sets the level higher.
ENV ASPNETCORE_HTTP_PORTS=8080 \
    DOTNET_NOLOGO=1 \
    Logging__LogLevel__Default=Information \
    Logging__LogLevel__Microsoft.AspNetCore=Warning
EXPOSE 8080
ENTRYPOINT ["dotnet", "/agent/Standard.Agents.Host.dll"]
