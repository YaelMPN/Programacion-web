FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY ["FacturPro.Api.csproj", "./"]
RUN dotnet restore "FacturPro.Api.csproj"

COPY . .
RUN dotnet publish "FacturPro.Api.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app

ENV ASPNETCORE_URLS=http://+:8080
ENV ASPNETCORE_ENVIRONMENT=Production
ENV TZ=America/Mexico_City

EXPOSE 8080
USER app
COPY --from=build /app/publish .

ENTRYPOINT ["dotnet", "FacturPro.Api.dll"]
