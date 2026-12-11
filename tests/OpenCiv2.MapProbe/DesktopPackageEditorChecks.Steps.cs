internal static partial class DesktopPackageEditorChecks
{
    // Owned M5-R01 fixture using the existing versioned scenario-step contract.
    // The package editor only captures it; the optional desktop host executes it after consent.
    private const string StepSource = """
        return function(s)
          local r=scenario.identity().recipients[1]
          assert(r.civilization==4)
          if s.phase=='start' then
            return {next='choice',data={},command='scenario.change-money civilization=4 amount=7'}
          elseif s.phase=='choice' then
            assert(s.previous.status=='Completed')
            local spec=[[{\"version\":1,\"kind\":\"choose\",\"prompt\":\"Edited package branch\",\"options\":[{\"id\":\"go\",\"label\":\"Go\"},{\"id\":\"stay\",\"label\":\"Stay\"}]}]]
            return {next='branch',data={},command='scenario.dialog recipient='..r.participant..' spec="'..spec..'"'}
          elseif s.phase=='branch' then
            assert(s.previous.result.outcome=='Accepted')
            local amount=s.previous.result.choice=='go' and 13 or 3
            return {next='done',data={},command='scenario.change-money civilization=4 amount='..amount}
          else
            assert(s.previous.status=='Completed')
            return {done=true,data={}}
          end
        end
        """;
}
