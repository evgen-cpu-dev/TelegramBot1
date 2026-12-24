FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# Копіюємо рішення та .csproj зі збереженням папки
COPY TelegramBot.sln ./
COPY TelegramBot/*.csproj ./TelegramBot/

RUN dotnet restore TelegramBot.sln

# Копіюємо решту файлів і публікуємо Release-збірку
COPY . .
RUN dotnet publish TelegramBot/TelegramBot.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
ENV DOTNET_RUNNING_IN_CONTAINER=true

COPY --from=build /app/publish .
# Замініть TelegramBot.dll на реальну назву вашого вихідного .dll
ENTRYPOINT ["dotnet", "TelegramBot.dll"]



