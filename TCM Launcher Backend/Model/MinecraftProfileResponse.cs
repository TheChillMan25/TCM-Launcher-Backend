using System.Text.Json.Serialization;

namespace TCM_Launcher_Backend.Model
{
    public class MinecraftProfileResponse
    {
        [JsonPropertyName("id")]
        public string UUID { get; set; }
        [JsonPropertyName("name")]
        public string Name { get; set; }
    }
}
