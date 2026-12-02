using System.Text;
using OpenCiv2.Core.State;

namespace OpenCiv2.Core;

/// <summary>S04 §5 ordered unit-name propagation. The caller owns exclusive editor
/// access and invokes this for changed unit types in ascending order, before event
/// export and rule publication. Numeric selectors and Loaded are not changed.</summary>
public static class ScenarioEventUnitNames
{
    public static int Rename(EventCollection collection, string previous, string replacement)
    {
        ArgumentNullException.ThrowIfNull(collection);
        ArgumentNullException.ThrowIfNull(previous);
        ArgumentNullException.ThrowIfNull(replacement);
        if (previous.Contains('\0') || replacement.Contains('\0'))
        { throw new ArgumentException("Event unit names cannot contain NUL"); }
        string bounded = string.Concat(replacement.EnumerateRunes().Take(14));
        int count = 0;
        ReadOnlySpan<int> fields = [0, 25, 29, 32];
        for (int i = 0; i < collection.Count; ++i)
        {
            var entry = collection.At(i);
            foreach (int field in fields)
            {
                var text = entry.Strings[field];
                if (text.Present && string.Equals(text.Value, previous, StringComparison.Ordinal))
                {
                    // Change shared logical backing, not just this reference. A later
                    // visit to an alias must observe the earlier write (S02 §2).
                    text.Value = bounded;
                    count = unchecked(count + 1);
                }
            }
        }
        return count;
    }
}
