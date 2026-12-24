using Newtonsoft.Json;

namespace TelegramBot;

public class WeatherDetails
{
    [JsonProperty("name")]
    public string Name { get; set; } = string.Empty;

    [JsonProperty("visibility")]
    public int Visibility { get; set; }

    [JsonProperty("timezone")]
    public int Timezone { get; set; }

    [JsonProperty("main")]
    public MainInfo Main { get; set; } = new();

    [JsonProperty("wind")]
    public WindInfo Wind { get; set; } = new();

    [JsonProperty("clouds")]
    public CloudsInfo Clouds { get; set; } = new();

    [JsonProperty("sys")]
    public SysInfo Sys { get; set; } = new();

    [JsonProperty("weather")]
    public List<WeatherItem> Weather { get; set; } = new();
}

public class MainInfo
{
    [JsonProperty("temp")]
    public double Temp { get; set; }

    [JsonProperty("feels_like")]
    public double FeelsLike { get; set; }

    [JsonProperty("pressure")]
    public double Pressure { get; set; } // hPa

    [JsonProperty("humidity")]
    public int Humidity { get; set; }
}

public class WindInfo
{
    [JsonProperty("speed")]
    public double Speed { get; set; } // м/с

    [JsonProperty("deg")]
    public int Deg { get; set; } // градуси

    [JsonProperty("gust")]
    public double? Gust { get; set; } // пориви, можуть бути null
}

public class CloudsInfo
{
    [JsonProperty("all")]
    public int All { get; set; }
}

public class SysInfo
{
    [JsonProperty("country")]
    public string Country { get; set; } = string.Empty;

    [JsonProperty("sunrise")]
    public long Sunrise { get; set; }

    [JsonProperty("sunset")]
    public long Sunset { get; set; }
}

public class WeatherItem
{
    [JsonProperty("main")]
    public string Main { get; set; } = string.Empty;

    [JsonProperty("description")]
    public string Description { get; set; } = string.Empty;
}

//старий код
//using Newtonsoft.Json;


//namespace TelegramBot
//{
//    internal class WeatherDetails
//    {
//        [JsonProperty("main")]
//        public MainData Main { get; set; } = new();

//        [JsonProperty("weather")]
//        public List<WeatherData> Weather { get; set; } = new();
//    }

//    class MainData
//    {
//        [JsonProperty("temp")]
//        public double Temp { get; set; }

//        [JsonProperty("humidity")]
//        public int Humidity { get; set; }
//    }


//    class WeatherData
//    {
//        [JsonProperty("description")]
//        public string Description { get; set; } = string.Empty;
//    }
//}