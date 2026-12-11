using System.Web.Script.Serialization;

namespace SwAiAddin
{
    internal static class Json
    {
        public static T Deserialize<T>(string body) where T : class
        {
            var serializer = new JavaScriptSerializer { MaxJsonLength = 1024 * 1024 };
            return serializer.Deserialize<T>(string.IsNullOrWhiteSpace(body) ? "{}" : body);
        }

        public static string Serialize(object value)
        {
            var serializer = new JavaScriptSerializer { MaxJsonLength = 32 * 1024 * 1024 };
            return serializer.Serialize(value);
        }
    }
}
