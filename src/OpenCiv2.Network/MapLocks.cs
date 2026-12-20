using OpenCiv2.Contracts;

namespace OpenCiv2.Network;

/// <summary>N02 §8. Coordinates alone decide conflicts, including the applicant's existing row.</summary>
public sealed class MapLocks
{
    public readonly record struct Row(int State, int Replies, MapPoint Source, MapPoint Destination);
    private static readonly Row Unlocked = new(-1, -1, new(-1, -1), new(-1, -1));
    private readonly Row[] rows = new Row[8];
    public MapLocks() => Reset();
    public Row this[int civilization] => rows[civilization];
    public void Reset() => Array.Fill(rows, Unlocked);
    public void Begin(int civilization) => rows[civilization] = rows[civilization] with { State = 0, Replies = 0 };
    public bool TryAcquire(int civilization, MapPoint source, MapPoint destination)
    {
        Begin(civilization);
        for (int i = 1; i <= 7; ++i)
        {
            var row = rows[i];
            if (source == row.Source || source == row.Destination || destination == row.Source || destination == row.Destination)
            {
                return false;
            }
        }
        rows[civilization] = new(0, 0, source, destination);
        return true;
    }
    public void Release(int civilization) => rows[civilization] = Unlocked;
    public void Reply(int civilization, int reply) => rows[civilization] = rows[civilization] with { Replies = reply };
    public void BeginRelease(int civilization) => rows[civilization] = rows[civilization] with { State = 0 };
    public void Released(int civilization) => rows[civilization] = rows[civilization] with { State = unchecked(rows[civilization].State + 1) };
    public void Synchronize(int civilization, MapPoint source, MapPoint destination) => rows[civilization] = new(0, 0, source, destination);
}
