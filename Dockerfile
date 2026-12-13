# Bygg
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/BilApp.Web/BilApp.Web.csproj src/BilApp.Web/
RUN dotnet restore src/BilApp.Web/BilApp.Web.csproj
COPY src/ src/
RUN dotnet publish src/BilApp.Web/BilApp.Web.csproj -c Release -o /app --no-restore

# Kjør
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app .
# Brukerdatabasen (SQLite) ligger i /app/data, som compose lagrer i et volum.
RUN mkdir -p /app/data && chown $APP_UID /app/data
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "BilApp.Web.dll"]
