FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS base
WORKDIR /app

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY ["src/SadcOrderManagement.Worker/SadcOrderManagement.Worker.csproj", "src/SadcOrderManagement.Worker/"]
COPY ["src/SadcOrderManagement.Domain/SadcOrderManagement.Domain.csproj", "src/SadcOrderManagement.Domain/"]
COPY ["src/SadcOrderManagement.Infrastructure/SadcOrderManagement.Infrastructure.csproj", "src/SadcOrderManagement.Infrastructure/"]
RUN dotnet restore "src/SadcOrderManagement.Worker/SadcOrderManagement.Worker.csproj"
COPY . .
RUN dotnet build "src/SadcOrderManagement.Worker/SadcOrderManagement.Worker.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "src/SadcOrderManagement.Worker/SadcOrderManagement.Worker.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "SadcOrderManagement.Worker.dll"]
