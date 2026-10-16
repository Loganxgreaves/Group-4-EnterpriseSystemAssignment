using System.Text.Json;

namespace SmartMeter.Contracts;

public static class MeterJson
{
   private static readonly JsonSerializerOptions _jsonSerializerOptions = new(JsonSerializerDefaults.Web);

   //Serialize
   public static string Serialize<T>(T value)
   {
      return JsonSerializer.Serialize(value, _jsonSerializerOptions);
   }
   
   //TryDeserialize
   public static bool TryDeserialize<T>(string? json, out T? value)
   {
      value = default(T);
      try
      {
         if (string.IsNullOrWhiteSpace(json))
         {
            return false;
         }
         value = JsonSerializer.Deserialize<T?>(json, _jsonSerializerOptions);
         return value is not null;
      }
      catch(JsonException)
      {
         return false;
      }

   }
}
