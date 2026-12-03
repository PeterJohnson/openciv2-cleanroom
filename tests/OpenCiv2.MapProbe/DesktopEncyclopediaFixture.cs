internal static class DesktopEncyclopediaFixture
{
    internal const string Describe = "@@ADVANCE_INDEX\n0\n-2\n@@Authored\nCaptured description\n@END\n"
        + "@CONCEPT_DESCRIPTIONS\n@@Concept\nCaptured concept\n@END\n";
    internal static string Pedia => "@PEDIACIVFACTS\n" + string.Concat(Enumerable.Range(0, 12).Select(i => "^Fact " + i + "\n"))
        + "^Expires\n@PEDIAUNITFACTS\n" + string.Concat(Enumerable.Range(0, 15).Select(i => "^Unit " + i + "\n"))
        + "@PEDIAIMPROVE1\n^Facility\n@END\n";
}
