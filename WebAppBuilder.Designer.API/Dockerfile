FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY Directory.Build.props ./
COPY Packages/ Packages/
COPY WebAppBuilder.ComponentModel/WebAppBuilder.ComponentModel.csproj WebAppBuilder.ComponentModel/
COPY WebAppBuilder.Designer.CSharp/WebAppBuilder.Designer.CSharp.csproj WebAppBuilder.Designer.CSharp/
COPY WebAppBuilder.Designer.Core/WebAppBuilder.Designer.Core.csproj WebAppBuilder.Designer.Core/
COPY WebAppBuilder.Designer.API/WebAppBuilder.Designer.API.csproj WebAppBuilder.Designer.API/
RUN dotnet restore WebAppBuilder.Designer.API/WebAppBuilder.Designer.API.csproj --source /src/Packages --source https://api.nuget.org/v3/index.json
COPY WebAppBuilder.ComponentModel/ WebAppBuilder.ComponentModel/
COPY WebAppBuilder.Designer.CSharp/ WebAppBuilder.Designer.CSharp/
COPY WebAppBuilder.Designer.Core/ WebAppBuilder.Designer.Core/
COPY WebAppBuilder.Designer.API/ WebAppBuilder.Designer.API/
RUN dotnet publish WebAppBuilder.Designer.API/WebAppBuilder.Designer.API.csproj --configuration Release --no-restore --output /app

FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
RUN mkdir -p /data/work && chown $APP_UID /data/work
USER $APP_UID
COPY --from=build /app .
ENTRYPOINT ["dotnet", "WebAppBuilder.Designer.API.dll"]
