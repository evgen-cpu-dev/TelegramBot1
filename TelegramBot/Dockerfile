# Етап 1: збірка та відновлення NuGet-залежностей
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# Копіюємо файли проєктів першими для кешування шарів NuGet
COPY *.sln ./
COPY */*.csproj ./
COPY *.csproj ./

# Якщо у вас один .csproj у корені, достатньо:
# COPY *.csproj ./
RUN dotnet restore

# Копіюємо решту вихідного коду
COPY . .

# Публікуємо Release-збірку без зайвих файлів
RUN dotnet publish -c Release -o /app/publish --no-restore

# Етап 2: легкий runtime-образ для запуску на Render
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app

# Захист від зайвого шуму/конфліктів у контейнері
ENV DOTNET_RUNNING_IN_CONTAINER=true
ENV ASPNETCORE_HTTP_PORTS=8080

COPY --from=build /app/publish .

# Render передає PORT у змінні середовища; запускаємо на 0.0.0.0
ENTRYPOINT ["sh", "-c", "exec dotnet TelegramBot.dll --urls http://0.0.0.0:${PORT:-8080}"]


