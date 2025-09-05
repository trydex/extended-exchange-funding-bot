FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS base
WORKDIR /app

FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src
COPY ["src/ExtendedExchangeBot/ExtendedExchangeBot.csproj", "ExtendedExchangeBot/"]
RUN dotnet restore "ExtendedExchangeBot/ExtendedExchangeBot.csproj"
COPY src/ .
WORKDIR "/src/ExtendedExchangeBot"
RUN dotnet build "ExtendedExchangeBot.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "ExtendedExchangeBot.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "ExtendedExchangeBot.dll"]