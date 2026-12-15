# Build:  docker build -t orrh-master .
# Run:    docker run -d --name orrh-master --restart unless-stopped -p 5000:5000 -e Master__HostPassword=changeme orrh-master
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY . .
RUN dotnet publish -c Release -o /out

FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
COPY --from=build /out .
ENV ASPNETCORE_URLS=http://0.0.0.0:5000
EXPOSE 5000
ENTRYPOINT ["dotnet", "OnlyRetroRobloxHere.MasterServer.dll"]
