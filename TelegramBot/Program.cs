using DotNetEnv;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using System.Text;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.ReplyMarkups;
using TelegramBot;
using System.Net;

Console.OutputEncoding = Encoding.UTF8;


if (File.Exists(".env"))
{
    Env.Load();
}

string botToken = Environment.GetEnvironmentVariable("TELEGRAM_BOT_TOKEN")
    ?? throw new InvalidOperationException("Не задано змінну середовища TELEGRAM_BOT_TOKEN");

string weatherApiKey = Environment.GetEnvironmentVariable("OPENWEATHER_API_KEY")
    ?? throw new InvalidOperationException("Не задано змінну середовища OPENWEATHER_API_KEY");

var builder = WebApplication.CreateBuilder(args);

// Реєструємо ключі та сервіс бота у DI-контейнері
builder.Services.AddSingleton(new BotOptions(botToken, weatherApiKey));
builder.Services.AddHttpClient();
builder.Services.AddHostedService<WeatherBotService>();

var app = builder.Build();

// Ендпоінт перевірки стану для Render
app.MapGet("/health", () => Results.Ok("OK"));

var port = Environment.GetEnvironmentVariable("PORT") ?? "8080";
app.Run($"http://0.0.0.0:{port}");

public record BotOptions(string BotToken, string WeatherApiKey);

public class WeatherBotService : BackgroundService
{
    private readonly BotOptions _options;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<WeatherBotService> _logger;

    public WeatherBotService(
        BotOptions options,
        IHttpClientFactory httpClientFactory,
        ILogger<WeatherBotService> logger)
    {
        _options = options;
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var botClient = new TelegramBotClient(_options.BotToken);

        await botClient.DeleteWebhookAsync(cancellationToken: stoppingToken);
        var botUser = await botClient.GetMe(cancellationToken: stoppingToken);
        _logger.LogInformation("Бот @{Username} запущено", botUser.Username);

        // Запускаємо polling із токеном зупинки stoppingToken (без Console.ReadLine!)
        botClient.StartReceiving(
            updateHandler: HandleUpdateAsync,
            errorHandler: HandlePollingErrorAsync,
            cancellationToken: stoppingToken
        );

        // Тримаємо фоновий сервіс активним, поки застосунок не зупинять
        await Task.Delay(Timeout.Infinite, stoppingToken);
    }

    private async Task HandleUpdateAsync(ITelegramBotClient botClient, Update update, CancellationToken cancellationToken)
    {
        try
        {
            if (update.Message is not { } message)
                return;

            switch (message.Type)
            {
                case MessageType.Text:
                    await HandleTextMessage(botClient, message, cancellationToken);
                    break;

                case MessageType.Location:
                    await HandleLocationMessage(botClient, message, cancellationToken);
                    break;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Помилка в обробці оновлення");
        }
    }

    private async Task HandleTextMessage(ITelegramBotClient botClient, Message message, CancellationToken cancellationToken)
    {
        switch (message.Text?.ToLower())
        {
            case "/start":
                await botClient.SendTextMessageAsync(
                    chatId: message.Chat.Id,
                    text: "Привіт! Я бот для отримання прогнозу погоди.\n" +
                          "Надішліть своє розташування:\n" +
                          "/weather - отримати прогноз погоди\n" +
                          "/help - допомога.",
                    cancellationToken: cancellationToken
                );
                break;

            case "/weather":
                ReplyKeyboardMarkup keyboardMarkup = new(
                    KeyboardButton.WithRequestLocation("Надіслати розташування"))
                {
                    ResizeKeyboard = true
                };
                await botClient.SendTextMessageAsync(
                    chatId: message.Chat.Id,
                    text: "Надішліть свої геодані для отримання прогнозу погоди.",
                    replyMarkup: keyboardMarkup,
                    cancellationToken: cancellationToken
                    //parseMode: ParseMode.Html
                );
                break;

            case "/help":
                await botClient.SendTextMessageAsync(
                    chatId: message.Chat.Id,
                    text: "Я бот для отримання прогнозу погоди за вашим розташуванням.\n" +
                          "Використовуйте команду /weather, щоб почати.",
                    cancellationToken: cancellationToken
                );
                break;

            default:
                await botClient.SendTextMessageAsync(
                    chatId: message.Chat.Id,
                    text: "Невідома команда. Спробуйте /start або /help.",
                    cancellationToken: cancellationToken
                );
                break;
        }
    }

    private async Task HandleLocationMessage(ITelegramBotClient botClient, Message message, CancellationToken cancellationToken)
    {
        if (message.Location is null)
            return;

        string weatherData = await GetWeatherForecast(message.Location.Latitude, message.Location.Longitude, cancellationToken);
        await botClient.SendTextMessageAsync(
            chatId: message.Chat.Id,
            text: weatherData,
            parseMode: ParseMode.Html,
            cancellationToken: cancellationToken
        );
    //    await botClient.SendTextMessageAsync(
    //    chatId: message.Chat.Id,
    //    text: weatherData,
    //    parseMode: ParseMode.Html,
    //    cancellationToken: cancellationToken
    //);

    }

    private async Task<string> GetWeatherForecast(double lat, double lon, CancellationToken cancellationToken)
    {
        string url = $"https://api.openweathermap.org/data/2.5/weather?lat={lat}&lon={lon}&appid={_options.WeatherApiKey}&lang=uk&units=metric";

        using HttpClient client = _httpClientFactory.CreateClient();
        HttpResponseMessage responseMessage = await client.GetAsync(url, cancellationToken);

        if (!responseMessage.IsSuccessStatusCode)
            return "Не вдалося отримати прогноз погоди. Спробуйте пізніше.";

        string body = await responseMessage.Content.ReadAsStringAsync(cancellationToken);

        try
        {
            var weather = JsonConvert.DeserializeObject<WeatherDetails>(body);

            if (weather is null)
                throw new Exception("Відповідь сервера порожня.");

            string sunrise = FormatUnixTime(weather.Sys.Sunrise, weather.Timezone);
            string sunset = FormatUnixTime(weather.Sys.Sunset, weather.Timezone);
            string advice = BuildWeatherAdvice(weather);

            string description = weather.Weather.FirstOrDefault()?.Description ?? "невідомо";
            description = char.ToUpper(description[0]) + description[1..];

            string city = string.IsNullOrWhiteSpace(weather.Name) ? "Ваше розташування" : weather.Name;
            string country = string.IsNullOrWhiteSpace(weather.Sys.Country) ? "" : $", {weather.Sys.Country}";

            double temp = Math.Round(weather.Main.Temp, 1);
            double feelsLike = Math.Round(weather.Main.FeelsLike, 1);
            int pressureMmHg = (int)Math.Round(weather.Main.Pressure * 0.75006);

            string windDir = GetWindDirection(weather.Wind.Deg);
            string safeCity = WebUtility.HtmlEncode(city);
            string safeCountry = WebUtility.HtmlEncode(country);
            string safeDescription = WebUtility.HtmlEncode(description);
            string safeAdvice = WebUtility.HtmlEncode(advice);

            string gustsText = weather.Wind.Gust.HasValue
                ? $" <i>(пориви до {Math.Round(weather.Wind.Gust.Value, 1)} м/с)</i>"
                : "";

            return
                $"📍 <b>Погода: {safeCity}{safeCountry}</b>\n" +
                $"⛅️ {safeDescription}\n\n" +
                $"🌡 <b>Температура:</b> {FormatSignedTemp(temp)} <i>(відчувається як {FormatSignedTemp(feelsLike)})</i>\n" +
                $"💨 <b>Вітер:</b> {Math.Round(weather.Wind.Speed, 1)} м/с, {windDir}{gustsText}\n" +
                $"💧 <b>Вологість:</b> {weather.Main.Humidity}% | 🧭 <b>Тиск:</b> {pressureMmHg} мм рт. ст.\n" +
                $"🌅 <b>Схід / Захід:</b> {sunrise} / {sunset}\n\n" +
                $"💡 <i>{safeAdvice}</i>";

            //string gustsText = weather.Wind.Gust.HasValue
            //    ? $" *(пориви до {Math.Round(weather.Wind.Gust.Value, 1)} м/с)*"
            //    : "";

            //string sunrise = FormatUnixTime(weather.Sys.Sunrise, weather.Timezone);
            //string sunset = FormatUnixTime(weather.Sys.Sunset, weather.Timezone);
            //string advice = BuildWeatherAdvice(weather);

            //return
            //    $"📍 **Погода: {city}{country}**\n" +
            //    $"⛅️ {description}\n\n" +
            //    $"🌡 **Температура:** {FormatSignedTemp(temp)} *(відчувається як {FormatSignedTemp(feelsLike)})*\n" +
            //    $"💨 **Вітер:** {Math.Round(weather.Wind.Speed, 1)} м/с, {windDir}{gustsText}\n" +
            //    $"💧 **Вологість:** {weather.Main.Humidity}% | 🧭 **Тиск:** {pressureMmHg} мм рт. ст.\n" +
            //    $"🌅 **Схід / Захід:** {sunrise} / {sunset}\n\n" +
            //    $"💡 *{advice}*";
        }
        catch (JsonException ex)
        {
            _logger.LogError(ex, "Помилка десеріалізації JSON");
            return "Сталася помилка при обробці відповіді сервера.";
        }
    }

    private static string FormatSignedTemp(double temp) =>
        temp > 0 ? $"+{temp:0.#}°C" : $"{temp:0.#}°C";

    private static string FormatUnixTime(long unixSeconds, int timezoneOffsetSeconds) =>
        DateTimeOffset.FromUnixTimeSeconds(unixSeconds + timezoneOffsetSeconds).ToString("HH:mm");

    private static string GetWindDirection(int deg)
    {
        string[] dirs = ["Пн", "Пн-Сх", "Сх", "Пд-Сх", "Пд", "Пд-Зх", "Зх", "Пн-Зх"];
        int index = (int)Math.Round(((deg % 360) / 45.0)) % 8;
        return dirs[index];
    }

    private static string BuildWeatherAdvice(WeatherDetails weather)
    {
        string main = weather.Weather.FirstOrDefault()?.Main.ToLowerInvariant() ?? "";

        if (main.Contains("rain") || main.Contains("drizzle"))
            return "Візьміть парасольку або дощовик — можливі опади.";
        if (weather.Wind.Speed >= 12)
            return "Сильний вітер — уникайте паркування під деревами та легких конструкцій.";
        if (weather.Visibility > 0 && weather.Visibility < 1000)
            return "Густий туман і низька видимість — будьте уважні на дорозі.";
        if (weather.Main.Temp <= 0 && main.Contains("snow"))
            return "Сніг і мороз — вдягайтесь тепліше та обережно на слизькому покритті.";
        if (weather.Main.FeelsLike < 5)
            return "Прохолодно — краще обрати теплий верхній одяг або вітрівку.";

        return "Комфортна погода, гарного дня.";
    }


    private Task HandlePollingErrorAsync(ITelegramBotClient botClient, Exception exception, CancellationToken cancellationToken)
    {
        _logger.LogError(exception, "Помилка polling");
        return Task.CompletedTask;
    }
}


//async Task HandleUpdateAsync(ITelegramBotClient botClient, Update update, CancellationToken cancellationToken)
//{
//    try
//    {
//        if (update.Message is { } message)
//        {
//            switch (message.Type)
//            {
//                case MessageType.Text:
//                    await HandleTextMessage(botClient, message, cancellationToken);
//                    break;

//                case MessageType.Location:
//                    await HandleLocationMessage(botClient, message, cancellationToken);
//                    break;
//            }
//        }
//    }
//    catch (Exception ex)
//    {
//        Console.WriteLine($"Помилка в обробці оновлення: {ex.Message}");
//    }
//}

//async Task HandleTextMessage(ITelegramBotClient botClient, Message message, CancellationToken cancellationToken)
//{
//    switch (message.Text!.ToLower())
//    {
//        case "/start":
//            await botClient.SendTextMessageAsync(
//                chatId: message.Chat.Id,
//                text: "Привіт! Я бот для отримання прогнозу погоди.\n" +
//                      "Надішліть своє розташування:\n" +
//                      "/weather - отримати прогноз погоди\n" +
//                      "/help - допомога.",
//                cancellationToken: cancellationToken
//            );
//            break;

//        case "/weather":
//            ReplyKeyboardMarkup keyboardMarkup = new(
//                KeyboardButton.WithRequestLocation("Надіслати розташування"))
//            {
//                ResizeKeyboard = true
//            };
//            await botClient.SendTextMessageAsync(
//                chatId: message.Chat.Id,
//                text: "Надішліть свої геодані для отримання прогнозу погоди.",
//                replyMarkup: keyboardMarkup,
//                cancellationToken: cancellationToken
//            );
//            break;

//        case "/help":
//            await botClient.SendTextMessageAsync(
//                chatId: message.Chat.Id,
//                text: "Я бот для отримання прогнозу погоди за вашим розташуванням.\n" +
//                      "Використовуйте команду /weather, щоб почати.",
//                cancellationToken: cancellationToken
//            );
//            break;

//        default:
//            await botClient.SendTextMessageAsync(
//                chatId: message.Chat.Id,
//                text: "Невідома команда. Спробуйте /start або /help.",
//                cancellationToken: cancellationToken
//            );
//            break;
//    }
//}

//async Task HandleLocationMessage(ITelegramBotClient botClient, Message message, CancellationToken cancellationToken)
//{
//    if (message.Location is null)
//        return;

//    string weatherData = await GetWeatherForecast(message.Location.Latitude, message.Location.Longitude);
//    await botClient.SendTextMessageAsync(
//        chatId: message.Chat.Id,
//        text: weatherData,
//        cancellationToken: cancellationToken
//    );
//}

//async Task<string> GetWeatherForecast(double lat, double lon)
//{
//    string apiKey = "92935eec08b5c63bb765efa3cd1ffaa1";
//    string url = $"https://api.openweathermap.org/data/2.5/weather?lat={lat}&lon={lon}&appid={apiKey}&lang=uk&units=metric";

//    using HttpClient client = new();
//    HttpResponseMessage responseMessage = await client.GetAsync(url);

//    if (!responseMessage.IsSuccessStatusCode)
//        return "Не вдалося отримати прогноз погоди. Спробуйте пізніше.";

//    string body = await responseMessage.Content.ReadAsStringAsync();

//    try
//    {
//        var weather = JsonConvert.DeserializeObject<WeatherDetails>(body);

//        if (weather is null)
//            throw new Exception("Відповідь сервера порожня.");

//        return $"Поточна погода:\n" +
//               $"Температура: {weather.Main.Temp} °C\n" +
//               $"Вологість: {weather.Main.Humidity}%\n" +
//               $"Опис: {weather.Weather.FirstOrDefault()?.Description}";
//    }
//    catch (JsonException ex)
//    {
//        Console.WriteLine($"Помилка десеріалізації JSON: {ex.Message}");
//        return "Сталася помилка при обробці відповіді сервера.";
//    }
//}

//async Task HandlePollingErrorAsync(ITelegramBotClient botClient, Exception exception, CancellationToken cancellationToken)
//{
//    Console.WriteLine($"Помилка: {exception.Message}");
//    Console.WriteLine($"StackTrace: {exception.StackTrace}");
//}



