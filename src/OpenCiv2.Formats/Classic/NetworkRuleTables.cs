using System.Buffers.Binary;
using System.Text;
using OpenCiv2.Core.Rules;

namespace OpenCiv2.Formats.Classic;

/// <summary>F03 Appendix A and N02 Appendix A. One set of backing bytes per peer.
/// Keep name ordinals, padding, reserved bytes and special terrain tails outside gameplay.</summary>
public sealed class NetworkRuleTables
{
    private readonly Dictionary<uint, byte[]> tables = new()
    {
        [23] = new byte[41],
        [24] = new byte[1600],
        [25] = new byte[536],
        [26] = new byte[28],
        [27] = new byte[1240],
        [28] = new byte[792],
        [29] = new byte[28],
        [30] = new byte[56],
        [33] = new byte[64],
        [34] = new byte[104],
        [35] = new byte[24],
        [36] = new byte[36]
    };

    public IEnumerable<uint> Kinds => tables.Keys;

    private readonly short[,] leaderText;

    // F03 ordinary empty strings do not allocate. Padded strings always do.
    // A received table supersedes these process-local ordinals in its entirety.
    public NetworkRuleTables(RuleState state, RuleInput input)
    {
        var rules = state.Definitions;
        // MGE 5.4.0f stock pool prefix (mixed captures, docs/m6.md 189).
        // The desktop may load localized text separately from its RuleState.
        int count = 891;
        int Ordinary(string text) => text.Length == 0 ? 0 : ++count;
        void Id(uint kind, int offset, int value) => BinaryPrimitives.WriteInt32LittleEndian(tables[kind].AsSpan(offset), value);
        for (int i = 0; i < rules.Advances.Length; i++)
        {
            Encoding.ASCII.GetBytes(RuleLoader.AdvanceCode((AdvanceReference)i), tables[24].AsSpan(i * 16, 4));
            Id(24, i * 16 + 4, ++count);
        }
        for (int i = 0; i < rules.Improvements.Length; i++)
        { Id(25, i * 8, ++count); }
        for (int i = 0; i < rules.Units.Length; i++)
        { Id(27, i * 20, ++count); }
        for (int i = 0; i < rules.Terrain.Length; i++)
        {
            if (i < 11)
            {
                Encoding.ASCII.GetBytes(RuleLoader.TerrainCode((TerrainResult)i), tables[28].AsSpan(i * 24, 4));
            }
            Id(28, i * 24 + 4, ++count);
        }
        int governmentBase = count + 1;
        for (int i = 0; i < rules.Governments.Length; i++)
        {
            Id(29, i * 4, ++count);
            Id(30, i * 8, ++count);
            Id(30, i * 8 + 4, ++count);
        }
        leaderText = new short[rules.Tribes.Length, 19];
        for (int i = 0; i < rules.Tribes.Length; i++)
        {
            leaderText[i, 3] = (short)++count;
            leaderText[i, 4] = (short)++count;
            leaderText[i, 1] = (short)++count;
            leaderText[i, 2] = (short)++count;
            for (int g = 0; g < rules.Governments.Length; g++)
            {
                leaderText[i, 5 + g * 2] = (short)(governmentBase + g * 3 + 1);
                leaderText[i, 6 + g * 2] = (short)(governmentBase + g * 3 + 2);
            }
            foreach (var title in input.TitleOverrides[i])
            {
                int index = 5 + (int)title.Government * 2;
                leaderText[i, index] = (short)Ordinary(title.Titles.Male);
                leaderText[i, index + 1] = (short)Ordinary(title.Titles.Female);
            }
        }
        for (int i = 0; i < rules.Commodities.Length; i++)
        { Id(33, i * 4, ++count); }
        for (int i = 0; i < rules.Orders.Length; i++)
        { Id(34, (i + 1) * 8, Ordinary(rules.Orders[i].Identity.Name)); }
        for (int i = 0; i < rules.Difficulties.Length; i++)
        { Id(35, i * 4, Ordinary(rules.Difficulties[i].Name)); }
        for (int i = 0; i < rules.DiplomaticAttitudes.Length; i++)
        { Id(36, i * 4, Ordinary(rules.DiplomaticAttitudes[i].Name)); }
    }

    // N02 section 7 needs pool indexes where F06 needs only the sign.
    // Preserve incoming indexes through publication and host transfer.
    public void ProjectLeader(int tribe, Span<byte> encoded, ReadOnlySpan<byte> previous)
    {
        int gender = encoded[4] == 0 ? 0 : 1;
        for (int i = 0; i < 19; i++)
        {
            int field = i == 0 ? 3 + gender : i;
            int prior = i == 0 && previous[4] != encoded[4] ? field : i;
            short received = BinaryPrimitives.ReadInt16LittleEndian(previous[(10 + prior * 2)..]);
            var target = encoded[(10 + i * 2)..];
            short marker = BinaryPrimitives.ReadInt16LittleEndian(target);
            // The original negates the pool index when a player takes
            // over an AI. A later restore can reverse that sign again.
            int index = received is 0 or short.MinValue ? leaderText[tribe, field] : Math.Abs((int)received);
            if (marker < 0)
            { index = received < 0 ? received : -index; }
            BinaryPrimitives.WriteInt16LittleEndian(target, (short)index);
        }
    }

    public byte[] Encode(uint kind, RuleTables rules)
    {
        byte[] bytes = (byte[])tables[kind].Clone();
        unchecked
        {
            switch (kind)
            {
                case 23:
                    CosmicConversion.Encode(rules.Cosmic).CopyTo(bytes, 0);
                    break;
                case 24:
                    for (int i = 0; i < rules.Advances.Length; i++)
                    {
                        var a = rules.Advances[i];
                        ReadOnlySpan<byte> fields = [(byte)(a.Enabled ? 1 : 0), (byte)a.AiValue, (byte)a.CivilizedAiModifier,
                            (byte)a.Category, (byte)a.Epoch, (byte)a.Prerequisites[0], (byte)a.Prerequisites[1]];
                        fields.CopyTo(bytes.AsSpan(i * 16 + 9));
                    }
                    break;
                case 25:
                    for (int i = 0; i < rules.Improvements.Length; i++)
                    {
                        var a = rules.Improvements[i];
                        ReadOnlySpan<byte> fields = [a.CostRows, a.Upkeep, (byte)a.Prerequisite];
                        fields.CopyTo(bytes.AsSpan(i * 8 + 4));
                    }
                    break;
                case 26:
                    for (int i = 0; i < bytes.Length; i++)
                    { bytes[i] = (byte)rules.WonderObsolescence[i]; }
                    break;
                case 27:
                    var flags = RuleCompatibility.CaptureUnitFlags(rules);
                    for (int i = 0; i < rules.Units.Length; i++)
                    {
                        var u = rules.Units[i];
                        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(i * 20 + 4),
                            StateConversion.EncodeUnitAbilities(u.Abilities) | (flags?[i] ?? 0));
                        ReadOnlySpan<byte> fields = [(byte)u.ObsoleteBy, (byte)u.Domain, u.Movement, u.Range,
                            u.Attack, u.Defense, u.HitPoints, u.Firepower, u.CostRows, u.Capacity, (byte)u.Role, (byte)u.Prerequisite];
                        fields.CopyTo(bytes.AsSpan(i * 20 + 8));
                    }
                    break;
                case 28:
                    for (int i = 0; i < rules.Terrain.Length; i++)
                    {
                        var t = rules.Terrain[i];
                        ReadOnlySpan<byte> fields = [t.MovementCost, t.DefenseFactor, t.Food, t.Shields, t.Trade];
                        fields.CopyTo(bytes.AsSpan(i * 24 + 8));
                        if (i < 11 && t.Work is { } w)
                        {
                            var a = w.Irrigation;
                            var b = w.Mining;
                            ReadOnlySpan<byte> work = [(byte)w.Transformation, (byte)a.Result, (byte)b.Result,
                                a.YieldBonus, b.YieldBonus, a.WorkTurns, b.WorkTurns, a.AiGovernmentThreshold, b.AiGovernmentThreshold];
                            work.CopyTo(bytes.AsSpan(i * 24 + 13));
                        }
                    }
                    break;
                case 34:
                    for (int i = 0; i < rules.Orders.Length; i++)
                    {
                        bytes[(i + 1) * 8 + 4] = (byte)rules.Orders[i].Shortcut.FirstOrDefault();
                    }
                    break;
            }
        }
        return bytes;
    }

    public void Receive(uint kind, ReadOnlySpan<byte> bytes, RuleTables rules)
    {
        if (!tables.TryGetValue(kind, out var backing) || bytes.Length != backing.Length)
        {
            throw new InvalidDataException("Unexpected rule table extent.");
        }
        static AdvanceReference Advance(byte value) => (AdvanceReference)unchecked((sbyte)value);
        static TerrainResult Result(byte value) => (TerrainResult)unchecked((sbyte)value);
        switch (kind)
        {
            case 23:
                var cosmic = CosmicConversion.Decode(bytes[..22].ToArray().Select(x => (int)x).ToArray());
                if (!bytes[..22].SequenceEqual(CosmicConversion.Encode(cosmic)))
                {
                    throw new InvalidDataException("Unsupported cosmic values.");
                }
                rules.Cosmic = cosmic;
                break;
            case 24:
                for (int i = 0; i < rules.Advances.Length; i++)
                {
                    var a = bytes[(i * 16)..];
                    rules.Advances[i] = rules.Advances[i] with
                    {
                        Enabled = a[9] != 0,
                        AiValue = unchecked((sbyte)a[10]),
                        CivilizedAiModifier = unchecked((sbyte)a[11]),
                        Category = (AdvanceCategory)a[12],
                        Epoch = (AdvanceEpoch)a[13],
                        Prerequisites = new([Advance(a[14]), Advance(a[15])])
                    };
                }
                rules.EnabledAdvanceCount = (ushort)rules.Advances.Count(a => a.Enabled);
                break;
            case 25:
                for (int i = 0; i < rules.Improvements.Length; i++)
                {
                    var a = bytes[(i * 8)..];
                    rules.Improvements[i] = rules.Improvements[i] with
                    {
                        CostRows = a[4],
                        Upkeep = a[5],
                        Prerequisite = Advance(a[6])
                    };
                }
                break;
            case 26:
                for (int i = 0; i < bytes.Length; i++)
                { rules.WonderObsolescence[i] = Advance(bytes[i]); }
                break;
            case 27:
                var flags = new uint[rules.Units.Length];
                for (int i = 0; i < rules.Units.Length; i++)
                {
                    var u = bytes[(i * 20)..];
                    uint bits = BinaryPrimitives.ReadUInt32LittleEndian(u[4..]);
                    flags[i] = bits & ~StateConversion.UnitAbilitiesMask;
                    rules.Units[i] = rules.Units[i] with
                    {
                        Abilities = StateConversion.DecodeUnitAbilities(bits),
                        ObsoleteBy = Advance(u[8]),
                        Domain = (RuleDomain)u[9],
                        Movement = u[10],
                        Range = u[11],
                        Attack = u[12],
                        Defense = u[13],
                        HitPoints = u[14],
                        Firepower = u[15],
                        CostRows = u[16],
                        Capacity = u[17],
                        Role = (RuleRole)u[18],
                        Prerequisite = Advance(u[19])
                    };
                }
                RuleCompatibility.ApplyUnitFlags(rules, new(flags));
                break;
            case 28:
                for (int i = 0; i < rules.Terrain.Length; i++)
                {
                    var t = bytes[(i * 24)..];
                    rules.Terrain[i] = rules.Terrain[i] with
                    {
                        MovementCost = t[8],
                        DefenseFactor = t[9],
                        Food = t[10],
                        Shields = t[11],
                        Trade = t[12],
                        Work = i >= 11 ? rules.Terrain[i].Work : new(new(Result(t[14]), t[16], t[18], t[20]),
                            new(Result(t[15]), t[17], t[19], t[21]), Result(t[13]))
                    };
                }
                break;
            case 34:
                for (int i = 0; i < rules.Orders.Length; i++)
                {
                    byte key = bytes[(i + 1) * 8 + 4];
                    rules.Orders[i] = rules.Orders[i] with { Shortcut = key == 0 ? "" : ((char)key).ToString() };
                }
                break;
        }
        bytes.CopyTo(backing);
    }
}
