using OpenCiv2.Core;

namespace OpenCiv2.Formats.Content;

/// <summary>P09 native throne fragments. The engine owns eligible upgrades and decline;
/// selected prose is captured once at the actual global-turn decision boundary.</summary>
public static class NativeThroneContent
{
    public const int MaximumCharacters = 65_536;
    public static ThroneUpgradeText Load(ResolvedPack pack)
    {
        var root = NativeTextFragments.Catalog(pack);
        var messages = new NativeTextFragments(root, ["throne.introduction", "throne.selection"]);
        string Fragment(string id)
        {
            var message = messages.Read(id, _ => throw new InvalidOperationException("Throne fragments have no parameters"));
            string text = message.Title is { Length: > 0 } title
                ? title + (message.Body.Length == 0 ? "" : "\n" + message.Body) : message.Body;
            if (text.Length > MaximumCharacters)
            {
                root.Error("throne fragment exceeds the supported message bound");
            }

            return text;
        }
        return new(Fragment("throne.introduction"), Fragment("throne.selection"));
    }
}
