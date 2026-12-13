using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Classic;
using OpenCiv2.Formats.Content;
using ClassicReader = OpenCiv2.Formats.Classic.TextReader;

namespace OpenCiv2.Session;

/// <summary>F03/C01/V06 classic resources for the local gameplay graph. The host selects
/// directories, language, labels, media and map compatibility. Rebind after world/rule
/// replacement; retained mission operations own when their option text is read.</summary>
public sealed class ClassicGameplayContent(TextWorkspace workspace, TextDirectories directories,
    TextFiles files, TextCase comparison)
{
    private ClassicReader Reader() => new(workspace, directories, files, comparison);

    public SinglePlayerGameplayContent Load(RuleState rules, CityPreferences preferences,
        StartingPositions starts, GameplayValues values, MapCompatibility mapCompatibility,
        IScenarioMedia media, Func<OwnedList<string>, OwnedList<string>> prepareScenarioText,
        string foodName, string spyAnnotation, string missionFilename = "GAME",
        IReadOnlyDictionary<int, string>? extraCommodityNames = null,
        IReadOnlyDictionary<int, CivilizationSet>? extraAdvancePresence = null, bool loadCityContent = true)
    {
        NameCatalog names = new([], ClassicText.Compare(comparison.Equal));
        if (loadCityContent)
        {
            using var reader = Reader();
            names = ClassicCityContent.LoadNames(reader, directories, comparison);
            preferences.Apply(ClassicCityContent.LoadPreferences(reader, rules, comparison));
        }

        CityMissionText? Missions()
        {
            using var reader = Reader();
            return ClassicCityMissionOptions.Read(reader, missionFilename, spyAnnotation);
        }
        RevoltOptionText? Revolt()
        {
            using var reader = Reader();
            return ClassicRevoltOptions.Read(reader, missionFilename);
        }

        OwnedList<string> Titles(byte[] section, int limit)
        {
            using var reader = Reader();
            var titles = new List<string>();
            try
            {
                if (reader.Open(missionFilename, section))
                {
                    while (titles.Count < limit && reader.NextLine())
                    {
                        var line = reader.Line;
                        if (!line.IsEmpty && line[0] == (byte)'@')
                        {
                            break;
                        }

                        titles.Add(ClassicText.DecodeWindows1252(line, "report title"));
                    }
                }
            }
            catch (Exception exception) when (exception is IOException or InvalidDataException or TextException)
            {
                return OwnedList<string>.Empty;
            }
            return new(titles);
        }

        (string Author, string Subject) Historian(int turn, HistorianTopic topic)
        {
            var names = Titles("HISTORIANS"u8.ToArray(), 256);
            var topics = Titles("HISTORIES"u8.ToArray(), 5);
            string name = names.Count > 1 && int.TryParse(names[0], out int count) && count > 0
                ? names[1 + Math.Abs(turn) % Math.Min(count, names.Count - 1)] : "";
            return (name, (int)topic < topics.Count ? topics[(int)topic] : "");
        }

        ThroneUpgradeText Throne()
        {
            using var reader = Reader();
            return ClassicThroneText.Read(reader, missionFilename);
        }

        OwnedList<ClassicEndingCaption> Endings(EndingKind kind)
        {
            using var reader = Reader();
            return ClassicEndingText.Read(reader, missionFilename, kind);
        }

        string? Arrival(TextParameters parameters)
        {
            using var reader = Reader();
            return ClassicEndingText.ReadArrivalNotice(reader, missionFilename, parameters);
        }

        return new(names, preferences, starts, values, mapCompatibility, media, prepareScenarioText,
            Missions, Revolt, foodName, extraCommodityNames, extraAdvancePresence)
        {
            Fame = female => Titles(female ? "FEMALEFAME"u8.ToArray() : "MALEFAME"u8.ToArray(), 24),
            HistorianText = Historian,
            WonderEras = () => Titles("WONDERS"u8.ToArray(), 4),
            Throne = Throne,
            EndingText = Endings,
            ArrivalText = Arrival,
            ProductionAdvice = () => new ClassicProductionAdviceText(Reader())
        };
    }
}
