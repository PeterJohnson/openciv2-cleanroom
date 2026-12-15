using System.Security.Cryptography;
using System.Text;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats.Content;
using OpenCiv2.Platform.Native;
using Xunit;

namespace OpenCiv2.Base.Tests;

public sealed partial class ClassicGameplayResourcesTests
{
    [Fact]
    public void Required_event_candidates_precede_ordinary_effects_and_remain_bounded()
    {
        Directory.CreateDirectory(Path.Combine(Home, "SOUND"));
        Directory.CreateDirectory(Path.Combine(Scenario, "SOUND"));
        foreach (string key in ClassicBases.Effects)
        {
            Put("home/SOUND/" + key, "home");
            Put("scenario/SOUND/" + key, "chosen");
        }
        var names = Enumerable.Range(0, 30).Select(i => $"effect{i}.wav").ToArray();
        foreach (string name in names) { Put("home/SOUND/" + name, "fallback"); }
        Put("scenario/SOUND/" + names[0], "");
        var required = Capture().CaptureAdditionalWaves(names);
        var all = required.CaptureOrdinaryEffects(new(root));
        var full = required.CaptureAdditionalWaves(Enumerable.Range(0, 34).Select(i => "extra" + i));
        Assert.Equal(128, full.Waves.Count);
        Assert.Same(full, full.CaptureOrdinaryEffects(new(root)));
        Assert.Throws<InvalidDataException>(() => full.CaptureAdditionalWaves(["overflow.wav"], tolerateWaveFailures: true));
        var file = Path.Combine(Scenario, "SOUND", "huge.wav");
        using (var output = File.Create(file)) { output.SetLength(ClassicGameplayResourcesCodec.MaximumWaveBytes + 1L); }
        var huge = required.CaptureAdditionalWaves(["huge.wav"], tolerateWaveFailures: true);
        Assert.Equal("over budget", huge.Waves.Single(w => w.Path.StartsWith(Scenario, StringComparison.Ordinal) && w.Path.EndsWith("huge.wav", StringComparison.Ordinal)).ReadFailure);
        Directory.Delete(root, true);
        var recovered = ClassicGameplayResourcesCodec.Decode(ClassicGameplayResourcesCodec.Encode(all));
        Assert.Equal(95, recovered.Waves.Count);
        Assert.Empty(recovered.ReadWave(Scenario + "\\SOUND\\" + names[0])!);
        foreach (string name in names.Skip(1))
        {
            Assert.Null(recovered.ReadWave(Scenario + "\\SOUND\\" + name));
            Assert.Equal("fallback"u8.ToArray(), recovered.ReadWave(Home + "\\SOUND\\" + name)!.ToArray());
        }
        foreach (string key in ClassicBases.Effects)
        { Assert.Equal("chosen"u8.ToArray(), recovered.ReadWave(Scenario + "\\SOUND\\" + key)!.ToArray()); }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Selected_articles_keep_F03_sections_and_P08_presence_after_cold_restore(bool describe, bool pedia)
    {
        if (describe) { Put("scenario/DESCRIBE.FRE", ""); }
        if (pedia) { Put("scenario/PEDIA.FRE", ""); }
        Put("home/DESCRIBE.FRE", "@@ADVANCE_INDEX\n-2\n");
        var rules = ClassicRulesContent.Builtin.Rules.Definitions;
        var files = new BaseFile[] {
            new("DESCRIBE", new(Encoding.Latin1.GetBytes("@@ADVANCE_INDEX\n0\n-2\n@@Entête\nÉtoile\n@END\n@CONCEPT_DESCRIPTIONS\n@@Voile\nMer\n@END\n"))),
            new("PEDIA",new(Encoding.Latin1.GetBytes("@PEDIACIVFACTS\n"+string.Concat(Enumerable.Repeat("^fait\n",12))+"^fin\n")))
        };
        var original = Capture();
        var selected = original.WithBases(new(ClassicBase.OpenCiv2, ClassicBase.Classic, new(files), new([])));
        byte[] image = ClassicGameplayResourcesCodec.Encode(selected);
        Assert.True(image.AsSpan().StartsWith("OC2GRC09"u8));
        Directory.Delete(root, true);
        var restored = ClassicGameplayResourcesCodec.Decode(image);
        Assert.Equal(image, ClassicGameplayResourcesCodec.Encode(restored));
        Assert.Equal("FRE", restored.Context.Extension);
        Assert.Equal(ClassicTextSnapshotCodec.Encode(original.Text), ClassicTextSnapshotCodec.Encode(restored.Text));
        var reader = restored.Encyclopedia;
        var index = reader.Load(rules, _ => "", "");
        Assert.Contains(index.Entries, e => e.Kind == EncyclopediaKind.Concept && e.Name == "Voile");
        Assert.Equal("Mer\r\n", reader.Description(EncyclopediaKind.Concept, 0, true).Text);
        Assert.Equal(describe ? "Étoile\r\n" : null, reader.Description(EncyclopediaKind.Advance, 0, true).Text);
        Assert.Equal(describe && !pedia, reader.AdvanceFacts(15).Facts.Count != 0);
        Assert.Null(ClassicGameplayResourcesCodec.Decode(ClassicGameplayResourcesCodec.Encode(original)).Bases);
    }

    [Fact]
    public void Selected_bases_reject_bad_flags_and_names_and_distinguish_empty_from_missing()
    {
        var effects = ClassicBases.Effects;
        Assert.Equal(35, effects.Count);
        var files = effects.Select((leaf, i) => new BaseFile(leaf, i == 0 ? new([]) : null, i == 1)).ToArray();
        var bases = new ClassicBases(ClassicBase.Classic, ClassicBase.GameDefault, new(files), new([]));
        var image = ClassicGameplayResourcesCodec.Encode(Capture().WithBases(bases));
        var selected = ClassicGameplayResourcesCodec.Decode(image).Bases!;
        Assert.Empty(selected.Files[0].Bytes!);
        Assert.True(selected.Files[1].Failed);
        Assert.Null(selected.Files[2].Bytes);
        Assert.False(selected.Files[2].Failed);
        Assert.Throws<InvalidDataException>(() => new ClassicBases(ClassicBase.Classic, ClassicBase.GameDefault, new(files.Reverse()), new([])));
        Assert.Throws<InvalidDataException>(() => new ClassicBases(ClassicBase.Classic, ClassicBase.GameDefault, new(files), new(["../file"])));
        int start = image.AsSpan().LastIndexOf(Encoding.Unicode.GetBytes(effects[0]));
        Assert.True(start > 20);
        foreach (int offset in new[] { start - 20, start - 16, start - 12, start - 8, start })
        {
            byte[] invalid = image.ToArray();
            invalid[offset] = 0xff;
            SHA256.HashData(invalid.AsSpan(0, invalid.Length - 32)).CopyTo(invalid, invalid.Length - 32);
            Assert.Throws<InvalidDataException>(() => ClassicGameplayResourcesCodec.Decode(invalid));
        }
    }
}
