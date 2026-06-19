FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS base
WORKDIR /app
EXPOSE 8080

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY ["src/SadcOrderManagement.Api/SadcOrderManagement.Api.csproj", "src/SadcOrderManagement.Api/"]
COPY ["src/SadcOrderManagement.Domain/SadcOrderManagement.Domain.csproj", "src/SadcOrderManagement.Domain/"]
COPY ["src/SadcOrderManagement.Infrastructure/SadcOrderManagement.Infrastructure.csproj", "src/SadcOrderManagement.Infrastructure/"]
RUN dotnet restore "src/SadcOrderManagement.Api/SadcOrderManagement.Api.csproj"
COPY . .
RUN dotnet build "src/SadcOrderManagement.Api/SadcOrderManagement.Api.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "src/SadcOrderManagement.Api/SadcOrderManagement.Api.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "SadcOrderManagement.Api.dll"]
