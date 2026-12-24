using Newtonsoft.Json;


namespace TelegramBot
{
    internal class WeatherDetails
    {
        [JsonProperty("main")]
        public MainData Main { get; set; } = new();

        [JsonProperty("weather")]
        public List<WeatherData> Weather { get; set; } = new();
    }

    class MainData
    {
        [JsonProperty("temp")]
        public double Temp { get; set; }

        [JsonProperty("humidity")]
        public int Humidity { get; set; }
    }


    class WeatherData
    {
        [JsonProperty("description")]
        public string Description { get; set; } = string.Empty;
    }
}

