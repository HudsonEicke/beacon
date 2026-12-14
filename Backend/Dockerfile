#build stage
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY ./Messaging_App.csproj ./
RUN dotnet restore
COPY . ./
ARG APP_VERSION=dev
RUN dotnet publish -c Release -o /app/publish --no-restore /p:UseAppHost=false "/p:InformationalVersion=$APP_VERSION"

#asp.net runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app/publish ./
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Messaging_App.dll"]
