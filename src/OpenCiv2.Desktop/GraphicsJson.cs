using System.Text.Json.Serialization;
using OpenCiv2.App;

[JsonSerializable(typeof(string[]))]
[JsonSerializable(typeof(ArtworkPreferences))]
internal sealed partial class GraphicsJson : JsonSerializerContext;
