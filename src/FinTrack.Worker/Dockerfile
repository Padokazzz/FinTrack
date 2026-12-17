FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY src/FinTrack.Worker/FinTrack.Worker.csproj src/FinTrack.Worker/packages.lock.json src/FinTrack.Worker/
COPY src/FinTrack.Application/FinTrack.Application.csproj src/FinTrack.Application/
COPY src/FinTrack.Domain/FinTrack.Domain.csproj src/FinTrack.Domain/
COPY src/FinTrack.Infrastructure/FinTrack.Infrastructure.csproj src/FinTrack.Infrastructure/
RUN dotnet restore src/FinTrack.Worker/FinTrack.Worker.csproj --locked-mode

COPY src/ src/
RUN dotnet publish src/FinTrack.Worker/FinTrack.Worker.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/runtime:10.0
WORKDIR /app
COPY --from=build /app/publish .
USER $APP_UID
ENTRYPOINT ["dotnet", "FinTrack.Worker.dll"]
