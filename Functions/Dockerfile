# build stage
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY . .
RUN dotnet restore Functions/Functions.csproj
RUN dotnet publish Functions/Functions.csproj -c Release -o /out

# runtime stage
FROM mcr.microsoft.com/azure-functions/dotnet-isolated:4-dotnet-isolated8.0
USER root
RUN apt-get update && apt-get install -y libfontconfig1 libfreetype6 libharfbuzz0b && rm -rf /var/lib/apt/lists/*
USER www-data
WORKDIR /home/site/wwwroot
COPY --from=build /out .
EXPOSE 80
