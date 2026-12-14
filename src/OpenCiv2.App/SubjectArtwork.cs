using OpenCiv2.Formats.Graphics;

namespace OpenCiv2.App;

internal sealed partial class RuleIconSource
{
    internal bool CustomRules { get; init; }

    // Slot labels from data/gameplay/classic-mge-5.4.0f/rules.json. A renamed
    // subject or an explicit scenario illustration retains its own rule icon.
    private static (string Name, int Category, int Epoch)? Subject(int slot) => slot switch
    {
        0 => ("Advanced Flight", 4, 3),
        1 => ("Alphabet", 3, 0),
        2 => ("Amphibious Warfare", 0, 3),
        3 => ("Astronomy", 3, 1),
        4 => ("Atomic Theory", 3, 2),
        5 => ("Automobile", 4, 3),
        6 => ("Banking", 1, 1),
        7 => ("Bridge Building", 4, 0),
        8 => ("Bronze Working", 4, 0),
        9 => ("Ceremonial Burial", 2, 0),
        10 => ("Chemistry", 3, 1),
        11 => ("Chivalry", 0, 1),
        12 => ("Code of Laws", 2, 0),
        13 => ("Combined Arms", 0, 3),
        14 => ("Combustion", 4, 2),
        15 => ("Communism", 2, 2),
        16 => ("Computers", 4, 3),
        17 => ("Conscription", 0, 2),
        18 => ("Construction", 4, 0),
        19 => ("The Corporation", 1, 2),
        20 => ("Currency", 1, 0),
        21 => ("Democracy", 2, 2),
        22 => ("Economics", 1, 2),
        23 => ("Electricity", 4, 2),
        25 => ("Engineering", 4, 0),
        27 => ("Espionage", 0, 3),
        28 => ("Explosives", 4, 2),
        29 => ("Feudalism", 0, 0),
        31 => ("Fundamentalism", 2, 2),
        35 => ("Gunpowder", 0, 1),
        36 => ("Horseback Riding", 0, 0),
        37 => ("Industrialization", 1, 2),
        38 => ("Invention", 4, 1),
        39 => ("Iron Working", 4, 0),
        42 => ("Leadership", 0, 1),
        43 => ("Literacy", 3, 0),
        46 => ("Map Making", 1, 0),
        47 => ("Masonry", 4, 0),
        49 => ("Mathematics", 3, 0),
        50 => ("Medicine", 1, 1),
        54 => ("Monarchy", 2, 0),
        55 => ("Monotheism", 2, 1),
        56 => ("Mysticism", 2, 0),
        57 => ("Navigation", 1, 1),
        60 => ("Philosophy", 2, 1),
        61 => ("Physics", 3, 1),
        64 => ("Polytheism", 2, 0),
        65 => ("Pottery", 1, 0),
        67 => ("Railroad", 1, 2),
        70 => ("Refrigeration", 1, 3),
        71 => ("The Republic", 2, 0),
        75 => ("Seafaring", 1, 0),
        78 => ("Steam Engine", 3, 2),
        79 => ("Steel", 4, 2),
        83 => ("Theory of Gravity", 3, 1),
        84 => ("Trade", 1, 0),
        86 => ("Warrior Code", 0, 0),
        87 => ("The Wheel", 4, 0),
        _ => null
    };

    private static readonly string[] wonders = [
        "Pyramids", "Hanging Gardens", "Colossus", "Lighthouse",
        "Great Library", "Oracle", "Great Wall", "Sun Tzu's War Academy",
        "King Richard's Crusade", "Marco Polo's Embassy", "Michelangelo's Chapel", "Copernicus' Observatory",
        "Magellan's Expedition", "Shakespeare's Theatre", "Leonardo's Workshop", "J. S. Bach's Cathedral",
        "Isaac Newton's College", "Adam Smith's Trading Co.", "Darwin's Voyage", "Statue of Liberty",
        "Eiffel Tower", "Women's Suffrage", "Hoover Dam", "Manhattan Project",
        "United Nations", "Apollo Program", "SETI Program", "Cure for Cancer",
    ];

    private RgbaImage? Illustration(string? icon, string picture)
    {
        if (icon is null || selection?.Image(icon) is not null &&
            (selection.Image(picture) is null || selection.Sources.Any(s =>
                s.Source is "accepted/ICONS" or "scenario/ICONS.BMP" or "scenario/ICONS.GIF")))
        { return null; }
        return Artwork(picture);
    }

    internal RgbaImage? AdvanceArt(int? slot, string name, int category, int epoch) =>
        !CustomRules && slot is int i && Subject(i) == (name, category, epoch)
            ? Illustration(RuleIconBindings.Technology(category, epoch), $"advance/{i}") : null;

    internal RgbaImage? WonderArt(int index, string name) =>
        !CustomRules && (uint)index < wonders.Length && name == wonders[index]
            ? Illustration(RuleIconBindings.Building(39 + index), $"resource/wonder.dll/gifs/{20000 + index}") : null;
}
