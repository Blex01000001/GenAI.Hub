using Microsoft.Extensions.Configuration;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace GenAI.Hub.AppServices.Configuration
{
    public static class AppConfig
    {
        public static Settings LoadSettings(string configPath = "appsettings.json")
        {
            var json = File.ReadAllText(configPath);
            return JsonSerializer.Deserialize<Dictionary<string, Settings>>(json)["API_KEYs"];
        }
    }
}
