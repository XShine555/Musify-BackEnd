# Build context: Backend repository root. See the Deploy repository README.
#
# Applies EF Core migrations, then exits. Musify.Infrastructure is both the
# migrations and the design-time startup project: it owns the
# IDesignTimeDbContextFactory and the EFCore.Design package. The connection
# string comes from the Database__ConnectionString env var (compose sets it),
# read via DatabaseDesignTimeFactory's AddEnvironmentVariables().
FROM mcr.microsoft.com/dotnet/sdk:11.0
# `dotnet ef` builds the project when it runs, so the source and the packages
# belong to the user that runs it.
USER $APP_UID
WORKDIR /home/app/src

COPY --chown=$APP_UID .editorconfig Directory.Build.props Directory.Packages.props dotnet-tools.json nuget.config ./
RUN dotnet tool restore
COPY --chown=$APP_UID Core/Musify.Domain/Domain.csproj                 Core/Musify.Domain/
COPY --chown=$APP_UID Core/Musify.Application/Application.csproj        Core/Musify.Application/
COPY --chown=$APP_UID Core/Musify.Infrastructure/Infrastructure.csproj Core/Musify.Infrastructure/
RUN dotnet restore Core/Musify.Infrastructure/Infrastructure.csproj

COPY --chown=$APP_UID Core/Musify.Domain         Core/Musify.Domain/
COPY --chown=$APP_UID Core/Musify.Application    Core/Musify.Application/
COPY --chown=$APP_UID Core/Musify.Infrastructure Core/Musify.Infrastructure/

WORKDIR Core/Musify.Infrastructure
ENTRYPOINT ["dotnet", "ef", "database", "update", "--context", "Database"]
