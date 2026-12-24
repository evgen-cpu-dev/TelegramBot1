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

# Render передає PORT у змінні середовища; запускаємо на 0.0.0.0
ENTRYPOINT ["sh", "-c", "exec dotnet TelegramBot.dll --urls http://0.0.0.0:${PORT:-8080}"]


