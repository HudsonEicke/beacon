#build stage
FROM mcr.microsoft.com/dotnet/sdk:10.0@sha256:aff8e56307cc2389d1b07d60a2d9512402361d445be6e24630e1edf89ae50bcd AS build
WORKDIR /src

COPY ./Messaging_App.csproj ./packages.lock.json ./
RUN dotnet restore --locked-mode
COPY . ./
ARG APP_VERSION=dev
RUN dotnet publish -c Release -o /app/publish --no-restore /p:UseAppHost=false "/p:InformationalVersion=$APP_VERSION"

#asp.net runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:10.0@sha256:a84a78a01d38f9fe54058562a507c0fc24f9193625a4d3df124755a985d14d72
WORKDIR /app
COPY --from=build /app/publish ./
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Messaging_App.dll"]
