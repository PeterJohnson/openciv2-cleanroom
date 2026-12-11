using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // V05 authored presentation content; not an original-game text observation.
    private static void AddNativeAudienceMessages(JsonObject document)
    {
        foreach (var (id, template) in new[] {
            ("end", "End audience"),
            ("propose-alliance", "Propose an alliance"),
            ("propose-peace", "Propose peace"),
            ("request-aid", "Request aid"),
            ("demand-tribute", "Demand tribute"),
            ("demand-withdrawal", "Demand withdrawal"),
            ("cancel-alliance", "Cancel alliance"),
            ("request-favor", "Request a favor"),
            ("offer-gift", "Offer a gift"),
            ("conversation", "Speak with the {name}"),
            ("join-war", "Join the {name} in war against the {target}?"),
            ("tribute", "Pay {number} gold in tribute to the {name}?"),
            ("give-technology", "Give {advance} to the {name}?"),
            ("over-abarrel", "The {name} also demand {advance}. Accept?"),
            ("decline", "Decline"),
            ("accept", "Accept"),
            ("cancel", "Cancel"),
            ("technology", "Technology"),
            ("gold", "Gold"),
            ("military-unit", "Military unit"),
            ("gift-technology", "Choose a technology to give"),
            ("gift-gold", "Choose gold to give"),
            ("gift-city", "Choose a city with a unit to give"),
            ("gift-unit", "Choose a unit to give"),
            ("gift", "Offer a gift to the {name}"),
            ("gold-amount", "{number} gold"),
            ("receive", "Receive emissary"),
            ("refuse", "Refuse"),
            ("intelligence", "Intelligence report"),
            ("receive-prompt", "Receive an emissary from {title} {leader} of the {name}?"),
            ("notice-continue-un", "Your {wonder} permits continued war with the {name}."),
            ("notice-continue-hawks", "The senate permits continued war with the {name}."),
            ("notice-senate-cease", "The senate requires a ceasefire with the {name}."),
            ("notice-wall-peace", "The {name}' {wonder} requires peace."),
            ("notice-unpeace", "The {name}' {wonder} requires peace."),
            ("notice-wall-cease", "The {name}' {wonder} requires a ceasefire."),
            ("notice-uncease", "The {name}' {wonder} requires a ceasefire."),
            ("notice-notorious-big", "The {name} denounce the conduct of the {target}."),
            ("notice-notorious-hate", "The {name} denounce their enemies, the {target}."),
            ("notice-attitude-ally", "Your allies, the {name}, are displeased with you."),
            ("notice-attitude-peace", "The {name} express displeasure despite your treaty."),
            ("notice-attitude", "The {name} express their displeasure."),
            ("notice-welcome-ally", "Your allies, the {name}, welcome you."),
            ("notice-welcome-peace", "The {name} welcome you in peace."),
            ("notice-welcome", "The {name} welcome you."),
            ("notice-doody-ally", "Your allies, the {name}, receive you again."),
            ("notice-doody", "The {name} receive you again."),
            ("notice-please-city", "The {name} ask you to withdraw forces near {city}."),
            ("notice-ally-plea", "Your allies, the {name}, need help against their enemies."),
            ("notice-ally-brag", "Your allies, the {name}, report an advantage over their enemies."),
            ("notice-patience-ally", "The {name} have no patience for further requests."),
            ("notice-cease-expire", "Your ceasefire with the {name} has expired."),
            ("notice-ambassadors", "You are exchanging ambassadors with the {name}. {unit} units can establish embassies."),
            ("attitude", " Attitude: {attitude}."),
            ("gift-notice-know-no", "The {name}: You have no new knowledge to offer us."),
            ("gift-notice-wasting", "The {name}: We regret that you chose not to offer a gift."),
            ("gift-notice-accept", "The {name}: We accept your gift."),
            ("gift-notice-military-none", "The {name}: There are no eligible military units to give us."),
            ("gift-notice-military-no", "The {name}: We cannot accept that military unit."),
            ("gift-notice-breakthrough", "The {name}: Your gift has made a breakthrough in {advance} possible."),
            ("audience-outa-here", "The {name} have ended this audience."),
            ("audience-begone", "The {name} dismiss your emissary."),
            ("audience-provoke", "The {name} have declared war on you."),
            ("audience-accursed-wall", "The {name} resent the protection of your {wonder}."),
            ("audience-accursed-un", "The {name} resent the protection of your {wonder}."),
            ("leader", "{title} {leader} of the {name}"),
            ("forced-reception", "{leader} insists that you receive an emissary because their civilization has nuclear weapons."),
            ("greeting", "An emissary from {leader} greets the {name}. Attitude: {attitude}."),
            ("vendetta", " Their civilization holds a vendetta against you."),
            ("nuclear-weapons", " Their civilization has nuclear weapons."),
            ("your-nuclear-weapons", "{leader} acknowledges your nuclear weapons."),
            ("both-nuclear-weapons", " Their civilization also has nuclear weapons.") })
        {
            var parameters = new JsonObject(); var body = new JsonArray(); int cursor = 0;
            foreach (Match match in Regex.Matches(template, "\\{([a-z]+)\\}"))
            {
                if (cursor < match.Index) body.Add((JsonNode)new JsonObject { ["text"] = template[cursor..match.Index] });
                string name = match.Groups[1].Value; parameters[name] = "text"; body.Add((JsonNode)new JsonObject { ["parameter"] = name });
                cursor = match.Index + match.Length;
            }
            if (cursor < template.Length) body.Add((JsonNode)new JsonObject { ["text"] = template[cursor..] });
            document["messages"]!.AsArray().Add((JsonNode)new JsonObject
            { ["id"] = "audience." + id, ["parameters"] = parameters, ["body"] = body, ["choices"] = new JsonArray() });
        }
    }
    private static void AuthorAudienceMessages(JsonObject document)
    {
        foreach (var message in document["messages"]!.AsArray().Where(m => ((string?)m!["id"])!.StartsWith("audience.", StringComparison.Ordinal)))
        {
            var body = new JsonArray(new JsonObject { ["text"] = (string?)message!["id"] + " café %STRING0 ^" });
            foreach (string parameter in message!["parameters"]!.AsObject().Select(p => p.Key))
            { body.Add((JsonNode)new JsonObject { ["text"] = " | " + parameter + "=" }); body.Add((JsonNode)new JsonObject { ["parameter"] = parameter }); }
            message["body"] = body;
        }
    }

    private static ResolvedPack AudienceTextPack(Action<JsonObject>? edit = null, string locale = "en")
    {
        var document = NativeThroneDocument(); AuthorAudienceMessages(document); edit?.Invoke(document);
        return NativeThronePack(document, locale);
    }
    private static void NativeAudienceTextCatalog()
    {
        foreach (string locale in new[] { "en", "fr" })
        {
            var reader = new NativeAudienceText(AudienceTextPack(locale: locale));
            var values = new AudienceTextValues(Name: "People %STRING1", Number: "23", Title: "Queen", Leader: "Morgan", Attitude: "Friendly",
                Advance: "Records", City: "Town ^", Target: "Neighbors", Unit: "Envoy", Wonder: "Library");
            foreach (var kind in Enum.GetValues<AudienceTextKind>())
            {
                string text = reader.Read(kind, values); Equal(true, text.StartsWith("audience.", StringComparison.Ordinal));
                Equal(true, text.Contains("café %STRING0 ^", StringComparison.Ordinal));
            }
            Equal("audience.gold-amount café %STRING0 ^ | number=23", reader.Read(AudienceTextKind.GoldAmount, values));
            Equal("audience.conversation café %STRING0 ^ | name=People %STRING1", reader.Read(AudienceTextKind.Conversation, values));
        }
        void Reject(Action<JsonObject, JsonObject> edit)
        {
            var pack = AudienceTextPack(d => edit(d, d["messages"]!.AsArray().Single(m => (string?)m!["id"] == "audience.gold-amount")!.AsObject()));
            ContentError("invalid-content", () => new NativeAudienceText(pack).Read(AudienceTextKind.GoldAmount, new(Number: "2")));
        }
        Reject((d, m) => d["messages"]!.AsArray().Remove(m)); Reject((d, m) => d["messages"]!.AsArray().Add(m.DeepClone()));
        Reject((_, m) => m["parameters"]!["invented"] = "text"); Reject((_, m) => m["parameters"]!["number"] = "integer");
        Reject((_, m) => m["choices"] = new JsonArray(new JsonObject { ["id"] = "execute" }));
        Reject((_, m) => m["body"] = new JsonArray());
        Reject((_, m) => m["body"] = new JsonArray(new JsonObject { ["text"] = new string('x', NativeAudienceText.MaximumCharacters + 1) }));
        Throws<InvalidDataException>(() => new NativeAudienceText(AudienceTextPack()).Read(AudienceTextKind.GoldAmount, new()));
    }
    public static void WithNativeAudienceTextOwner(Action<SinglePlayerGame, SessionRuntime, int> run, Action<JsonObject>? edit = null)
        => WithNativeForeignTextOwner((game, runtime, other) =>
        {
            int actor = game.Player.Identity.Observer.Value; var world = runtime.World;
            world.Civilizations[actor].Treaties[other] = world.Civilizations[other].Treaties[actor] = new() { Alliance = true, Peace = true, Embassy = true };
            world.Civilizations[other].Attitude[actor] = 0; world.Civilizations[other].DiploRequestCount = 0;
            world.Civilizations[actor].Gold = 200; world.Civilizations[other].Gold = 300;
            run(game, runtime, other);
        }, d => { AuthorAudienceMessages(d); edit?.Invoke(d); });
    private static CommandId OpenNativeAudience(SinglePlayerGame game, int other)
    {
        var command = OpenNativeForeign(game); ForeignReply(game, command, 16 + other);
        for (int i = 0; i < 100 && game.Player.Result(command)!.Interaction?.Spec.Prompt.StartsWith("audience.conversation", StringComparison.Ordinal) != true; ++i)
        {
            var step = game.Player.Result(command)!;
            if (step.Status.Terminal()) throw new InvalidOperationException("Native audience ended before conversation: " + step.Code);
            if (step.Interaction is { } question) ForeignReply(game, command, question.Spec.Choices.Contains(0) ? 0 : question.Spec.Choices[0]);
            else Equal(true, game.AdvanceOne());
        }
        Equal(true, game.Player.Result(command)!.Interaction!.Spec.Prompt.StartsWith("audience.conversation", StringComparison.Ordinal));
        return command;
    }
    private static void NativeAudienceTextRestore()
    {
        foreach (bool accepted in new[] { false, true }) WithNativeAudienceTextOwner((game, runtime, other) =>
        {
            int actor = game.Player.Identity.Observer.Value;
            using var recording = BeginFixtureNativeReplay(game);
            var command = OpenNativeAudience(game, other);
            foreach (int choice in new[] { 8, 2, 50, 0 })
            {
                var prompt = game.Player.Result(command)!.Interaction!;
                Equal(game.Player.Identity.Observer, prompt.Observer);
                Equal(true, prompt.Spec.Prompt.StartsWith("audience.", StringComparison.Ordinal));
                if (accepted) Equal(true, game.Player.Reply(prompt.Id, choice).Accepted);
                WithRestoredNativeOwnerState(RoundTripNativeOwner(game.CaptureNativeScenarioOwner()), (restored, target) =>
                {
                    SameGovernmentOwners(game, runtime, restored.Game, target, command);
                    if (accepted) { Equal(true, game.AdvanceOne()); Equal(true, restored.Game.AdvanceOne()); }
                    else
                    {
                        var random = target.GameplayRandom.Capture(); Equal(false, restored.Game.AdvanceOne());
                        Equal(prompt, restored.Game.Player.Result(command)!.Interaction); Equal(random, target.GameplayRandom.Capture());
                        ForeignReply(game, command, choice); ForeignReply(restored.Game, command, choice);
                    }
                    SameGovernmentOwners(game, runtime, restored.Game, target, command);
                    Equal(game.Player.ObserveNotices(), restored.Game.Player.ObserveNotices());
                });
            }
            Equal(CommandStatus.Completed, game.Player.Result(command)!.Status);
            Equal(150, runtime.World.Civilizations[actor].Gold); Equal(350, runtime.World.Civilizations[other].Gold);
            Equal(false, runtime.World.Diplomacy.MeetingActive || runtime.World.Diplomacy.AiMeetingActive);
            Equal(1, game.Player.ObserveNotices()!.Items.Count(n => n.Text.StartsWith("audience.gift-notice-accept", StringComparison.Ordinal)));
            Equal(1, game.Player.Result(command)!.Committed.Count(e => e.Name == "diplomacy.audience.completed"));
            WithReplayedNativeScenario(recording.Capture(), (_, target) => SameNativeReplayWorld(runtime, target));
        }, d =>
        {
            // Unavailable allied actions must not read or require their native fragments.
            foreach (string suffix in new[] { "propose-alliance", "propose-peace", "demand-tribute", "demand-withdrawal" })
                d["messages"]!.AsArray().Remove(d["messages"]!.AsArray().Single(m => (string?)m!["id"] == "audience." + suffix));
        });
    }
    private static void NativeAudienceTextFailure()
    {
        foreach (bool afterPayment in new[] { false, true }) WithNativeAudienceTextOwner((game, runtime, other) =>
        {
            int actor = game.Player.Identity.Observer.Value;
            var command = OpenNativeAudience(game, other); ForeignReply(game, command, 8); ForeignReply(game, command, 2);
            if (afterPayment)
            {
                ForeignReply(game, command, 50);
                // The required acceptance notice fails after the treasury effect, before cleanup.
            }
            Equal(CommandStatus.Failed, game.Player.Result(command)!.Status);
            Equal(afterPayment ? 150 : 200, runtime.World.Civilizations[actor].Gold);
            Equal(afterPayment ? 350 : 300, runtime.World.Civilizations[other].Gold);
            Equal(true, runtime.World.Diplomacy.AiMeetingActive);
            var before = NativeWorldCodec.Encode(runtime.World, runtime.Process); var random = runtime.GameplayRandom.Capture();
            Equal(false, game.AdvanceOne()); Sequence(before, NativeWorldCodec.Encode(runtime.World, runtime.Process)); Equal(random, runtime.GameplayRandom.Capture());
        }, d => d["messages"]!.AsArray().Remove(d["messages"]!.AsArray().Single(m => (string?)m!["id"] ==
            (afterPayment ? "audience.gift-notice-accept" : "audience.gold-amount"))));
    }
    private static void NativeAudienceTextPrivacy() => WithNativeAudienceTextOwner((game, runtime, other) =>
    {
        var command = OpenNativeAudience(game, other); ForeignReply(game, command, 8); ForeignReply(game, command, 2);
        var question = game.Player.Result(command)!.Interaction!;
        var foreign = SessionClient(runtime, (byte)other);
        Equal(null, foreign.Result(command)); Equal(false, foreign.Reply(question.Id, 50).Accepted);
        Equal(false, foreign.ObserveNotices()!.Items.Any(n => n.Text.StartsWith("audience.", StringComparison.Ordinal)));
        Equal(question, game.Player.Result(command)!.Interaction);
        ForeignReply(game, command, 50); ForeignReply(game, command, 0);
        Equal(150, runtime.World.Civilizations[game.Player.Identity.Observer.Value].Gold);
        Equal(350, runtime.World.Civilizations[other].Gold);
        Equal(false, foreign.ObserveNotices()!.Items.Any(n => n.Text.StartsWith("audience.", StringComparison.Ordinal)));
    });
    private static void NativeAudienceTextNotices()
    {
        using var runtime = new SessionRuntime(new(), new(318));
        var reader = new NativeAudienceText(AudienceTextPack());
        runtime.RegisterCommand(CommandDefinitionFor(_ => new TestContinuation((context, _) =>
        {
            context = context with { AudienceText = reader.Read };
            var p = new SinglePlayerDiplomacyPresentation(() => context, () => 3);
            var party = new DiplomaticParty(2, "River Folk", "River"); var third = new DiplomaticParty(4, "Coast Folk", "Coastal");
            foreach (var kind in Enum.GetValues<ConversationNoticeKind>().Where(k => k != ConversationNoticeKind.SchismTutorial))
                p.Notice(new ConversationNotice(kind, 2, party, Third: third, CityName: "Harbor", UnitName: "Envoy"));
            foreach (var kind in Enum.GetValues<AudienceNoticeKind>()) p.Notice(new AudienceNotice(kind, 2, party, 0));
            foreach (var kind in Enum.GetValues<DiplomaticGiftNoticeKind>()) p.Notice(new DiplomaticGiftNotice(kind, 2, party, 0, new(7, "Star Charts")));
            var emissary = new SinglePlayerEmissaryPresentation(() => context);
            var actor = new EmissarySpeaker(2, "Ada", "Queen", "River Folk", "River", true);
            var other = new EmissarySpeaker(1, "Morgan", "King", "Hill Folk", "Hill", false);
            foreach (var kind in Enum.GetValues<EmissaryNoticeKind>()) emissary.Notice(new(kind, actor, other, 0, 2, true, true));
            return CommandDone(1);
        })));
        runtime.BeginClientSession(new()); var initiator = SessionClient(runtime); var receiver = SessionClient(runtime, 2); var viewer = SessionClient(runtime, 3);
        var command = initiator.Submit(CommandRequestFor()).Correlation.Command; Equal(true, runtime.AdvanceOne());
        Equal(CommandStatus.Completed, initiator.Result(command)!.Status);
        var notices = receiver.ObserveNotices()!.Items;
        Equal(Enum.GetValues<ConversationNoticeKind>().Length - 1 + Enum.GetValues<AudienceNoticeKind>().Length + Enum.GetValues<DiplomaticGiftNoticeKind>().Length + 3, notices.Count);
        Equal(true, notices.All(n => n.Text.StartsWith("audience.", StringComparison.Ordinal)));
        Equal(true, notices.Any(n => n.Text.Contains("advance=Star Charts", StringComparison.Ordinal)));
        Equal(true, notices.Any(n => n.Text.Contains("audience.vendetta", StringComparison.Ordinal)));
        Equal(true, notices.Any(n => n.Text.Contains("city=Harbor", StringComparison.Ordinal)));
        Equal(0, initiator.ObserveNotices()!.Items.Count); Equal(0, viewer.ObserveNotices()!.Items.Count);
        Equal(0UL, runtime.GameplayRandom.Draws); Equal(0UL, runtime.PresentationRandom.Draws);
    }
}
