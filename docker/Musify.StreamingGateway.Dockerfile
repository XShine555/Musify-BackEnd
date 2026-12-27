# Build context: Backend repository root.
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src

COPY Directory.Build.props Directory.Packages.props nuget.config ./
COPY Hosts/Musify.StreamingGateway/StreamingGateway.csproj Hosts/Musify.StreamingGateway/
RUN dotnet restore Hosts/Musify.StreamingGateway/StreamingGateway.csproj

COPY . .
RUN dotnet publish Hosts/Musify.StreamingGateway/StreamingGateway.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS runtime
WORKDIR /app
COPY --from=build /app ./
ENV ASPNETCORE_URLS=http://+:8081
EXPOSE 8081
USER $APP_UID
ENTRYPOINT ["dotnet", "Musify.StreamingGateway.dll"]
