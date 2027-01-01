FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS base
USER $APP_UID
WORKDIR /app
EXPOSE 8080
EXPOSE 8081

FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY Directory.Packages.props .
COPY Directory.Build.props .
COPY Directory.Build.targets .
COPY Sources/Nivaes.Pailink.Web/Nivaes.Pailink.Web.csproj Sources/Nivaes.Pailink.Web/
RUN dotnet restore ./Sources/Nivaes.Pailink.Web/Nivaes.Pailink.Web.csproj
COPY . .
WORKDIR /src/Sources/Nivaes.Pailink.Web
RUN dotnet build ./Nivaes.Pailink.Web.csproj -c $BUILD_CONFIGURATION -o /app/build

FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish ./Nivaes.Pailink.Web.csproj -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet","Nivaes.Pailink.Web.dll"]
