using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace KinopoiskUnofficialInfo.ApiClient
{
    public class BadCountryConverter : JsonConverter
    {
        public override bool CanConvert(System.Type objectType)
            => objectType == typeof(Country);

        public override object ReadJson(JsonReader reader, System.Type objectType, object existingValue, JsonSerializer serializer)
        {
            if (reader.TokenType == JsonToken.Null || reader.TokenType == JsonToken.Undefined)
                return new Country();

            var obj = JObject.Load(reader);
            return new Country
            {
                Country1 = obj.Value<string>("country")
            };
        }

        public override void WriteJson(JsonWriter writer, object value, JsonSerializer serializer)
            => throw new NotImplementedException();
    }
}
