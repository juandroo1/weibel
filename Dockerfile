# Build context: repository root. One build stage, four runtime targets:
#   weibel  CLI (docker compose run --rm weibel ...)
#   evals   eval runner (profile evals)
#   mocks   replay mock MCP server (profiles evals and test)
#   web     web UI (profile web)

FROM mcr.microsoft.com/dotnet/sdk:10.0.404 AS build
WORKDIR /src

# Restore in its own layer: only reruns when project files or central props change.
COPY global.json Directory.Build.props Directory.Packages.props .editorconfig ./
COPY src/Weibel.Core/Weibel.Core.csproj src/Weibel.Core/
COPY src/Weibel.Agents/Weibel.Agents.csproj src/Weibel.Agents/
COPY src/Weibel.Workflow/Weibel.Workflow.csproj src/Weibel.Workflow/
COPY src/Weibel.Cli/Weibel.Cli.csproj src/Weibel.Cli/
COPY src/Weibel.Evals/Weibel.Evals.csproj src/Weibel.Evals/
COPY src/Weibel.Mocks/Weibel.Mocks.csproj src/Weibel.Mocks/
COPY src/Weibel.Web/Weibel.Web.csproj src/Weibel.Web/Tailwind.targets src/Weibel.Web/tailwind.json src/Weibel.Web/
RUN dotnet restore src/Weibel.Cli/Weibel.Cli.csproj \
 && dotnet restore src/Weibel.Evals/Weibel.Evals.csproj \
 && dotnet restore src/Weibel.Mocks/Weibel.Mocks.csproj \
 && dotnet restore src/Weibel.Web/Weibel.Web.csproj

# Tailwind standalone CLI in its own layer: downloaded and checked against the SHA-256 in tailwind.json
# (to /src/.tools; .dockerignore keeps a local copy out of the context).
RUN dotnet msbuild src/Weibel.Web/Weibel.Web.csproj -t:TailwindInstall -nologo -v:m

COPY src/ src/
# Instructions of the agents, embedded into Weibel.Agents at build time.
COPY prompts/ prompts/

FROM build AS publish-weibel
RUN dotnet publish src/Weibel.Cli/Weibel.Cli.csproj -c Release -o /app --no-restore -p:UseAppHost=false

FROM build AS publish-evals
RUN dotnet publish src/Weibel.Evals/Weibel.Evals.csproj -c Release -o /app --no-restore -p:UseAppHost=false

FROM build AS publish-mocks
RUN dotnet publish src/Weibel.Mocks/Weibel.Mocks.csproj -c Release -o /app --no-restore -p:UseAppHost=false

FROM build AS publish-web
RUN dotnet publish src/Weibel.Web/Weibel.Web.csproj -c Release -o /app --no-restore -p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/runtime:10.0 AS weibel
WORKDIR /app
COPY --from=publish-weibel /app .
# Runs, checkpoints and outputs (volume weibel-data); owned by the non-root user so a new volume is writable.
RUN mkdir /data && chown "$APP_UID" /data
ENV WEIBEL_DATA_DIR=/data
# Non-root user provided by the .NET images (UID 1654).
USER $APP_UID
ENTRYPOINT ["dotnet", "weibel.dll"]

FROM mcr.microsoft.com/dotnet/runtime:10.0 AS evals
WORKDIR /app
COPY --from=publish-evals /app .
# Runs of the evals are working data only; the results go to /evals/results (bind mount).
RUN mkdir /data && chown "$APP_UID" /data
ENV WEIBEL_DATA_DIR=/data
USER $APP_UID
ENTRYPOINT ["dotnet", "Weibel.Evals.dll"]

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS mocks
WORKDIR /app
COPY --from=publish-mocks /app .
# Listens on ASPNETCORE_HTTP_PORTS=8080 (default of the aspnet image).
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Weibel.Mocks.dll"]

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS web
WORKDIR /app
COPY --from=publish-web /app .
# Shares the runs with the CLI (volume weibel-data).
RUN mkdir /data && chown "$APP_UID" /data
ENV WEIBEL_DATA_DIR=/data
# In the container network; Compose publishes the port only on 127.0.0.1 (AK-5.1).
ENV WEIBEL_WEB_URLS=http://0.0.0.0:8080
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Weibel.Web.dll"]
