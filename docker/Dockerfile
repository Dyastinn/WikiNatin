# Always built on the chip of this machine, because the result runs on every one.
FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source
COPY global.json Directory.Build.props ./
COPY src/WikiNatin.Data/WikiNatin.Data.csproj src/WikiNatin.Data/
COPY src/WikiNatin.Web/WikiNatin.Web.csproj src/WikiNatin.Web/
RUN dotnet restore src/WikiNatin.Web
# With .git, when it is there, so the footer can say which commit this is.
COPY . .
RUN dotnet publish src/WikiNatin.Web --no-restore -c Release -o /app
RUN mkdir -p /data/files

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
# Uploads. A new volume gets the owner of this folder.
COPY --from=build --chown=1654:1654 /data /data
USER $APP_UID
EXPOSE 8080
# The image has no curl, so bash asks /health itself.
HEALTHCHECK --interval=10s --timeout=5s --start-period=20s \
    CMD ["bash", "-c", "exec 3<>/dev/tcp/127.0.0.1/8080 && printf 'GET /health HTTP/1.0\\r\\n\\r\\n' >&3 && head -n 1 <&3 | grep -q ' 200 '"]
ENTRYPOINT ["dotnet", "WikiNatin.Web.dll"]
