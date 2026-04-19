using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace GenAI.Hub.AppServices.Models.Response
{
    public class FormResponse
    {
        [JsonPropertyName("status")]
        public string Status { get; set; }

        //public int Page { get; set; }
        [JsonPropertyName("message")]
        public string Message { get; set; }

        [JsonPropertyName("dimensions")]
        public List<Dictionary<string, string>> Dimensions { get; set; }
    }
}
