using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // Authored V04/V05 presentation fixtures, not original-game observations.
    private static void AddNativeDiplomacyMessages(JsonObject document)
    {
        foreach (var (id, template) in new[] {
            ("research-goal", "Research goal"),
            ("receive-technology", "Choose technology to receive"),
            ("decline", "Decline"),
            ("buy-technology", "Buy technology"),
            ("technology-sale", "Buy {advance} from the {name} for {number} gold?"),
            ("offer-technology", "Offer {advance}"),
            ("technology-exchange", "The {name} propose a technology exchange, offering {advance}."),
            ("opening-alliance", "Accept an alliance with the {name}?"),
            ("opening-solidarity", "Prove solidarity by declaring war on the {target}?"),
            ("opening-grant-cease", "Accept a ceasefire with the {name}?"),
            ("opening-peace", "Accept peace with the {name}?"),
            ("opening-technology", "Accept {advance} and a ceasefire from the {name}?"),
            ("opening-gold", "Accept {number} gold and a ceasefire from the {name}?"),
            ("opening-gold-for-peace", "Accept {number} gold for peace with the {name}?"),
            ("opening-grovel", "Accept the {name}' treasury and available technologies for a ceasefire?"),
            ("accept", "Accept"),
            ("treaty-technology", "Give {advance} to the {name} to negotiate {treaty}?"),
            ("treaty-gold", "Pay the {name} {number} gold to negotiate {treaty}?"),
            ("treaty-solidarity", "Join the {name} in war against the {target}?"),
            ("leave", "Leave"),
            ("exchange-technology", "Exchange technology"),
            ("join-war", "Join a war"),
            ("exchange-maps", "Exchange maps"),
            ("back", "Back"),
            ("oppose", "Choose a civilization to oppose"),
            ("favor", "Ask the {name} for a favor"),
            ("war-payment", "Pay the {name} {price} to declare war on the {target}?"),
            ("gold-price", "{number} gold"),
            ("technology-price", "{advance} and {second}"),
            ("ally-bonus", " They offer {number} gold."),
            ("ally-request", "The {name} request help against the {target}.{payment}"),
            ("declare-war", "Declare war"),
            ("other-cities", "{city} and other cities"),
            ("withdraw-demand", "The {name} demand that your forces withdraw from near {city}."),
            ("border-warning", "The {name} warn that your forces are intruding near {city}."),
            ("ends-alliance", " This ends your alliance with the {target}."),
            ("war-alliance", "The {name} request an alliance and war against the {target}.{payment}{alliance}"),
            ("war-payment-technology", " They offer you {number} gold and {advance}."),
            ("war-payment-gold", " They offer you {number} gold."),
            ("withdraw", "Withdraw"),
            ("fight", "Refuse and fight"),
            ("continue", "Continue"),
            ("ally-declare-war", "Ally and declare war"),
            ("break-peace", "This will violate your peace treaty."),
            ("break-tribute", "This will violate your ceasefire and tribute agreement."),
            ("break-ceasefire", "This will violate your ceasefire."),
            ("anger", "This will anger their civilization."),
            ("cancel", "Cancel"),
            ("proceed", "Proceed"),
            ("attack", "Attack the {name}? {consequence}"),
            ("technology-notice-refused-medium", "The {name}: We decline to exchange knowledge."),
            ("technology-notice-refused-mad", "The {name}: We will not exchange knowledge with you!"),
            ("technology-notice-wonder-blocked", "The {name}: We will not exchange technology while competing for {wonder}."),
            ("technology-notice-not-now", "The {name}: We are not ready for another technology exchange."),
            ("technology-notice-unavailable", "The {name}: We have no technology available for this exchange."),
            ("technology-notice-gift", "The {name}: We offer you {advance} as a gift."),
            ("technology-notice-petty", "The {name}: Your proposed technology exchange is insufficient."),
            ("treaty-notice-no-small", "The {name}: Your civilization is too weak for {treaty}."),
            ("treaty-notice-no-thanks", "The {name}: We are not interested in {treaty}."),
            ("treaty-notice-no-patience", "The {name}: We have no patience for further proposals of {treaty}."),
            ("treaty-notice-no-dislike", "The {name}: Our relations do not favor {treaty}."),
            ("treaty-notice-no-winning", "The {name}: We will not strengthen your position by agreeing to {treaty}."),
            ("treaty-notice-no-betray-weak", "The {name}: We cannot trust you to honor {treaty}."),
            ("treaty-notice-thanks-anyway", "The {name}: We appreciate your gift, but decline {treaty}."),
            ("treaty-notice-goodbye", "The {name}: These negotiations are over."),
            ("favor-notice-map-no", "The {name}: We decline to exchange maps."),
            ("favor-notice-no-contact", "The {name}: We have no contact with the {target}."),
            ("favor-notice-at-war", "The {name}: We are already at war with the {target}."),
            ("favor-notice-refused-war", "The {name}: We will not go to war with the {target}."),
            ("favor-notice-eternal-allies", "The {name}: We will not betray our allies, the {target}."),
            ("favor-notice-unaffordable", "The {name}: You cannot afford the agreed payment."),
            ("favor-notice-declare", "The {name}: We have declared war on the {target}."),
            ("favor-notice-betray-ally", "The {name}: The {target} have learned of your betrayal of their alliance."),
            ("favor-notice-betray-peace", "The {name}: The {target} have learned of your betrayal of the peace treaty."),
            ("demand-notice-provoke", "The {other}: Your demands provoke us. We are at war!"),
            ("demand-notice-apologize", "The {other}: We apologize and have withdrawn our intruding forces."),
            ("demand-notice-no-violators", "The {other}: We have no forces violating your territory."),
            ("demand-notice-feeble", "The {other}: Your threats do not impress us."),
            ("demand-notice-sympathy", "The {other}: We sympathize, but cannot meet your request."),
            ("demand-notice-feeble-ally", "The {other}: Even as allies, we cannot meet your demand."),
            ("demand-notice-taunt-ally", "The {other}: You demand too much of your allies."),
            ("demand-notice-give-gold", "The {other}: We will give you {number} gold."),
            ("demand-notice-give-technology", "The {other}: We will share {advance} with you."),
            ("opening-notice-did-not-prove", "The {name} are not convinced of your solidarity."),
            ("opening-notice-continue-un", "Your {wonder} permits continued war with the {name}."),
            ("opening-notice-continue-hawks", "The senate permits continued war with the {name}."),
            ("opening-notice-overrule-cease", "The senate requires acceptance of a ceasefire with the {name}."),
            ("opening-notice-wall-over-cease", "The {name}' {wonder} requires a ceasefire."),
            ("opening-notice-un-over-cease", "The {name}' {wonder} requires a ceasefire."),
            ("opening-notice-continue-war", "War with the {name} continues."),
            ("opening-notice-worthless", "The {name} doubt that you will honor the ceasefire."),
            ("opening-notice-overrule-peace", "The senate requires peace with the {name}."),
            ("opening-notice-wall-over-peace", "The {name}' {wonder} requires peace."),
            ("opening-notice-un-over-peace", "The {name}' {wonder} requires peace."),
            ("opening-notice-no-peace", "No peace agreement was reached with the {name}."),
            ("contact-city", " City: {city}."),
            ("contact-sign-alliance", "The {name} and the {other} are forming an alliance against the {target}."),
            ("war-notice-alliance-cancelled", "The alliance between the {name} and the {other} has ended."),
            ("war-notice-ally-helps", "The {target} are joining the {name} against the {other}."),
            ("war-notice-ally-activated", "The {name} have called on the {target} to join the war against the {other}."),
            ("war-notice-joined-war", "The {name} are joining their allies, the {target}, in war against the {other}."),
            ("attack-notice-allied", "You cannot attack your allies, the {name}."),
            ("attack-notice-overruled", "The senate under {government} blocks an attack on the {name}."),
            ("attack-notice-united-nations", "An attack on the {name} is permitted despite their {wonder}."),
            ("attack-notice-hawks", "The senate permits an attack on the {name}."),
            ("attack-notice-aggressor", "The senate permits an attack on the {name} because of their aggression."),
            ("contact-notice-un-force", "The {name} must make peace with the {other} because of {wonder}."),
            ("contact-notice-wall-force", "The {name} must make peace with the {other} because of {wonder}."),
            ("contact-notice-ally-makes-peace", "Your allies, the {name}, are making peace with the {other}."),
            ("contact-notice-sign-peace", "The {name} and the {other} are signing a peace treaty."),
            ("contact-notice-cancel-allied", "The alliance between the {name} and the {other} is ending."),
            ("contact-notice-ally-makes-war", "Your allies, the {name}, are going to war with the {other}."),
            ("contact-notice-declare-war", "The {name} and the {other} are going to war."),
            ("contact-notice-cancel-peace", "The peace treaty between the {name} and the {other} is ending in war."),
            ("treaty-alliance", "an alliance"),
            ("treaty-peace", "a peace treaty"),
            ("treaty-ceasefire", "a ceasefire"),
            ("treaty-agreed", "The {name} and the {other} have agreed to {treaty}."),
            ("did-not-help", "The {name} are disappointed that you did not help against the {target}."),
            ("alliance-cancelled", "Your alliance with the {name} has ended."),
            ("maps-accepted", "The {name} agree to exchange maps."),
            ("technology-taken", "The {name} have taken your knowledge of {advance}."),
            ("alliance", "an alliance"),
            ("peace", "peace") })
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
            { ["id"] = "diplomacy." + id, ["parameters"] = parameters, ["body"] = body, ["choices"] = new JsonArray() });
        }
    }
    private static void AuthorDiplomacyMessages(JsonObject document)
    {
        foreach (var message in document["messages"]!.AsArray().Where(m => ((string?)m!["id"])!.StartsWith("diplomacy.", StringComparison.Ordinal)))
        {
            var body = new JsonArray(new JsonObject { ["text"] = (string?)message!["id"] + " café %STRING0 ^" });
            foreach (string parameter in message!["parameters"]!.AsObject().Select(p => p.Key))
            { body.Add((JsonNode)new JsonObject { ["text"] = " | " + parameter + "=" }); body.Add((JsonNode)new JsonObject { ["parameter"] = parameter }); }
            message["body"] = body;
        }
    }

    private static ResolvedPack DiplomacyTextPack(Action<JsonObject>? edit = null, string locale = "en")
    {
        var document = NativeThroneDocument(); AuthorDiplomacyMessages(document); edit?.Invoke(document);
        return NativeThronePack(document, locale);
    }
    private static void NativeDiplomacyTextCatalog()
    {
        foreach (string locale in new[] { "en", "fr" })
        {
            var reader = new NativeDiplomacyText(DiplomacyTextPack(locale: locale));
            var values = new DiplomacyTextValues(Name: "People %STRING1", Number: "-23", Other: "Neighbors", Target: "Coast",
                Advance: "Records", Second: "Tools", Treaty: "Accord", City: "Town ^", Wonder: "Library", Government: "Assembly",
                Payment: "Reward", Alliance: "Obligation", Price: "Cost", Consequence: "Result");
            foreach (var kind in Enum.GetValues<DiplomacyTextKind>())
            {
                string text = reader.Read(kind, values); Equal(true, text.StartsWith("diplomacy.", StringComparison.Ordinal));
                Equal(true, text.Contains("café %STRING0 ^", StringComparison.Ordinal));
            }
            Equal("diplomacy.gold-price café %STRING0 ^ | number=-23", reader.Read(DiplomacyTextKind.GoldPrice, values));
            Equal("diplomacy.technology-price café %STRING0 ^ | advance=Records | second=Tools", reader.Read(DiplomacyTextKind.TechnologyPrice, values));
        }
        void Reject(Action<JsonObject, JsonObject> edit)
        {
            var pack = DiplomacyTextPack(d => edit(d, d["messages"]!.AsArray().Single(m => (string?)m!["id"] == "diplomacy.gold-price")!.AsObject()));
            ContentError("invalid-content", () => new NativeDiplomacyText(pack).Read(DiplomacyTextKind.GoldPrice, new(Number: "2")));
        }
        Reject((d, m) => d["messages"]!.AsArray().Remove(m)); Reject((d, m) => d["messages"]!.AsArray().Add(m.DeepClone()));
        Reject((_, m) => m["parameters"]!["invented"] = "text"); Reject((_, m) => m["parameters"]!["number"] = "integer");
        Reject((_, m) => m["choices"] = new JsonArray(new JsonObject { ["id"] = "execute" }));
        Reject((_, m) => m["body"] = new JsonArray());
        Reject((_, m) => m["body"] = new JsonArray(new JsonObject { ["text"] = new string('x', NativeDiplomacyText.MaximumCharacters + 1) }));
        Throws<InvalidDataException>(() => new NativeDiplomacyText(DiplomacyTextPack()).Read(DiplomacyTextKind.GoldPrice, new()));
    }
    private static void NativeDiplomacyTextNotices()
    {
        using var runtime = new SessionRuntime(new(), new(319));
        var reader = new NativeDiplomacyText(DiplomacyTextPack());
        List<(CivilizationSlot Recipient, string Text)> delivered = [];
        runtime.RegisterCommand(CommandDefinitionFor(_ => new TestContinuation((context, _) =>
        {
            var publish = context.Notify!;
            context = context with { DiplomacyText = reader.Read, Notify = (recipient, text) => { delivered.Add((recipient, text)); publish(recipient, text); } };
            var p = new SinglePlayerDiplomacyPresentation(() => context, () => 3);
            var first = new DiplomaticParty(2, "River Folk", "River"); var second = new DiplomaticParty(4, "Coast Folk", "Coastal");
            var third = new DiplomaticParty(5, "Hill Folk", "Hill");
            foreach (var kind in Enum.GetValues<TechnologyNegotiationNoticeKind>()) p.Notice(new TechnologyNegotiationNotice(kind, 2, first, 0, 0, new(7, "Charts"), "Archive"));
            foreach (var kind in Enum.GetValues<OpeningTreatyNoticeKind>()) p.Notice(new OpeningTreatyNotice(kind, 2, first, 0));
            foreach (bool alliance in new[] { false, true }) foreach (var kind in Enum.GetValues<TreatyNegotiationNoticeKind>()) p.Notice(new TreatyNegotiationNotice(kind, 2, first, alliance, 0));
            foreach (var kind in Enum.GetValues<DiplomaticFavorNoticeKind>()) p.Notice(new DiplomaticFavorNotice(kind, 2, first, third, 0));
            foreach (var kind in Enum.GetValues<DiplomaticDemandNoticeKind>()) p.Notice(new DiplomaticDemandNotice(kind, 2, first, 0, 0, Gold: -7, Advance: new(7, "Charts")));
            foreach (var kind in Enum.GetValues<AttackNoticeKind>()) p.Notice(new AttackNotice(kind, first, second, Government.Republic));
            foreach (var kind in Enum.GetValues<NegotiatedTreatyKind>()) p.Notice(new NegotiatedTreatyNotice(kind, first, second));
            foreach (var kind in Enum.GetValues<DiplomaticWarNoticeKind>())
            {
                p.Notice(new DiplomaticWarNotice(kind, first, second, third, 2));
                p.Notice(new DiplomaticWarNotice(kind, first, second, third));
            }
            foreach (var kind in Enum.GetValues<ContactNoticeKind>()) p.Notice(new ContactNotice(kind, first, second, third, new(0), "Harbor"));
            p.DidNotHelp(new(2, first, third)); p.CancelledAlliance(2, first); p.Accepted(2, first); p.Notice(new TakenTechnologyNotice(1, 2, 7, "River Folk", "Charts"));
            // Optional city and treaty wording must be selected only by the actual branch.
            var sparse = new NativeDiplomacyText(DiplomacyTextPack(d =>
            {
                foreach (string suffix in new[] { "contact-city", "alliance", "peace" })
                    d["messages"]!.AsArray().Remove(d["messages"]!.AsArray().Single(m => (string?)m!["id"] == "diplomacy." + suffix));
            }));
            context = context with { DiplomacyText = sparse.Read };
            p.Notice(new ContactNotice(ContactNoticeKind.SignNato, first, second, third));
            p.Notice(new TreatyNegotiationNotice(TreatyNegotiationNoticeKind.Goodbye, 2, first, true, 0));
            context = context with { DiplomacyText = (_, _) => new string('x', 40_000) };
            Throws<InvalidDataException>(() => p.Notice(new ContactNotice(ContactNoticeKind.SignAllied, first, second, third, new(0), "Harbor")));
            return CommandDone(1);
        })));
        runtime.BeginClientSession(new()); var initiator = SessionClient(runtime); var receiver = SessionClient(runtime, 2); var viewer = SessionClient(runtime, 3);
        var command = initiator.Submit(CommandRequestFor()).Correlation.Command; Equal(true, runtime.AdvanceOne());
        Equal(CommandStatus.Completed, initiator.Result(command)!.Status);
        var notices = receiver.ObserveNotices()!.Items; var announcements = viewer.ObserveNotices()!.Items;
        Equal(72, delivered.Count(n => n.Recipient.Value == 2)); Equal(64, notices.Count); Equal(15, announcements.Count); Equal(0, initiator.ObserveNotices()!.Items.Count);
        Equal(true, delivered.All(n => n.Text.StartsWith("diplomacy.", StringComparison.Ordinal)));
        Sequence(delivered.Where(n => n.Recipient.Value == 2).TakeLast(64).Select(n => n.Text), notices.Select(n => n.Text));
        Equal(true, notices.Concat(announcements).All(n => n.Text.StartsWith("diplomacy.", StringComparison.Ordinal)));
        foreach (string marker in new[] { "advance=Charts", "number=-7", "diplomacy.alliance", "diplomacy.peace", "target=Hill Folk" })
            Equal(true, delivered.Any(n => n.Recipient.Value == 2 && n.Text.Contains(marker, StringComparison.Ordinal)));
        Equal(true, announcements.Any(n => n.Text.Contains("city=Harbor", StringComparison.Ordinal)));
        Equal(0UL, runtime.GameplayRandom.Draws); Equal(0UL, runtime.PresentationRandom.Draws);
    }
    private static void NativeDiplomacyTextRequests()
    {
        var reader = new NativeDiplomacyText(DiplomacyTextPack());
        foreach (var input in new[] { OperationInputKind.Cancel, OperationInputKind.Timeout })
            for (int stage = 0; stage < 3; ++stage)
            {
                var f = new TreatyFixture(stage < 2 ? [TreatyPayment(stage == 0 ? "secret" : "gold")] : []);
                if (stage == 0) { f.T.Know(1, 94); f.World.Diplomacy.BestTechnology = 94; }
                if (stage < 2) f.World.Civilizations[2].DiploRequestCount = 2;
                else { f.World.Diplomacy.WarTarget = 3; f.World.Globals.PowerRank[1] = 7; f.World.Globals.Difficulty = Difficulty.Chieftain; }
                var context = new OperationContext(f.World, f.Data.Process, f.T.T.Random, new(1, "native-treaty"),
                    new(default, new(1)), default, (_, _) => { }, () => { })
                { DiplomacyText = reader.Read };
                using var op = new TreatyNegotiationOperation(f.Begin(), c => new((ulong)c), _ => throw new InvalidOperationException());
                var prompt = op.Resume(context, new()).Interaction!;
                Equal(true, prompt.Prompt.StartsWith("diplomacy.treaty-", StringComparison.Ordinal));
                Sequence(new[] { 0, 1 }, prompt.Choices); Equal("diplomacy.accept café %STRING0 ^", prompt.Options![1].Label);
                Equal(CommandStatus.Completed, op.Resume(context, new(input)).Status);
                Equal(false, f.World.Civilizations[1].Treaties[2].Alliance); Equal(5000, f.World.Civilizations[1].Gold);
                Equal(false, f.World.Civilizations[2].Advances.Contains(94)); f.T.T.Random.RequireChoicesConsumed();
            }
        foreach (bool accept in new[] { false, true })
        {
            var f = new OpeningTreatyFixture();
            var context = new OperationContext(f.World, f.Data.Process, f.F.T.T.Random, new(1, "native-opening"),
                new(default, new(1)), default, (_, _) => { }, () => { })
            { DiplomacyText = reader.Read };
            using var op = new OpeningTreatyOperation(f.Begin(), c => new((ulong)c), _ => throw new InvalidOperationException());
            var prompt = op.Resume(context, new()).Interaction!;
            Equal(true, prompt.Prompt.StartsWith("diplomacy.opening-alliance", StringComparison.Ordinal));
            Equal("diplomacy.accept café %STRING0 ^", prompt.Options!.Single(o => o.Value == 0).Label);
            Equal(CommandStatus.Completed, op.Resume(context, new(OperationInputKind.Choice, accept ? 0 : 1)).Status);
            Equal(accept, f.World.Civilizations[1].Treaties[2].Alliance); f.F.T.T.Random.RequireChoicesConsumed();
        }
        foreach (bool sale in new[] { false, true })
        {
            var f = new TechnologyFixture(sale ? [] : [TradeGreeting()]);
            if (sale) { f.Know(2, 90); f.World.Diplomacy.WantedTechnology = 90; }
            else f.Pair();
            var core = sale ? f.Service.BeginSale(1, 2, 0, "sale") : f.Begin();
            var context = new OperationContext(f.World, f.T.Data.Process, f.T.Random, new(1, "native-technology"),
                new(default, new(1)), default, (_, _) => { }, () => { })
            { DiplomacyText = reader.Read, AudienceText = new NativeAudienceText(DiplomacyTextPack()).Read };
            using var op = new DiplomaticTechnologyOperation(core, c => new((ulong)c), _ => throw new InvalidOperationException());
            var prompt = op.Resume(context, new()).Interaction!;
            if (!sale) prompt = op.Resume(context, new(OperationInputKind.Choice, 0)).Interaction!;
            Equal(true, prompt.Prompt.StartsWith(sale ? "diplomacy.technology-sale" : "diplomacy.technology-exchange", StringComparison.Ordinal));
            Equal(CommandStatus.Completed, op.Resume(context, new(OperationInputKind.Cancel)).Status);
            Equal(5000, f.World.Civilizations[1].Gold); Equal(false, f.World.Civilizations[1].Flags.TradedTechnology); f.T.Random.RequireChoicesConsumed();
        }
        foreach (var (peace, ceasefire, tribute, suffix) in new[] { (true, true, true, "break-peace"), (false, true, true, "break-tribute"), (false, true, false, "break-ceasefire"), (false, false, true, "anger") })
        {
            var f = new AttackFixture(); f.World.Civilizations[1].Treaties[2] = new() { Contact = true, Peace = peace, Ceasefire = ceasefire, Tribute = tribute };
            var before = f.World.Civilizations[1].Treaties[2];
            var context = new OperationContext(f.World, f.Data.Process, new(1, "native-attack"), new(1, "native-attack"), new(default, new(1)), default, (_, _) => { }, () => { }) { DiplomacyText = reader.Read };
            using var op = new AttackConfirmationOperation(f.Begin(new() { Contact = true }), c => new((ulong)c));
            var prompt = op.Resume(context, new()).Interaction!;
            Equal(true, prompt.Prompt.Contains("diplomacy." + suffix, StringComparison.Ordinal));
            Equal(CommandStatus.Completed, op.Resume(context, new(OperationInputKind.Choice, 1)).Status);
            Equal(before, f.World.Civilizations[1].Treaties[2]); // Permission does not declare war.
        }
    }
    public static void WithNativeDiplomacyTextOwner(Action<SinglePlayerGame, SessionRuntime, int> run, Action<JsonObject>? edit = null)
        => WithNativeAudienceTextOwner((game, runtime, other) =>
        {
            int actor = game.Player.Identity.Observer.Value;
            runtime.World.Civilizations[actor].Advances = runtime.World.Civilizations[actor].Advances.With(AdvanceIds.MapMaking);
            runtime.World.Civilizations[other].Advances = runtime.World.Civilizations[other].Advances.With(AdvanceIds.MapMaking);
            runtime.World.Map.TileAt(new(2, 2)).RevealedTo = CivilizationSet.Only(other);
            run(game, runtime, other);
        }, d => { AuthorDiplomacyMessages(d); edit?.Invoke(d); });
    private static void NativeDiplomacyTextRestore()
    {
        foreach (bool accepted in new[] { false, true }) WithNativeDiplomacyTextOwner((game, runtime, other) =>
        {
            int actor = game.Player.Identity.Observer.Value;
            using var recording = BeginFixtureNativeReplay(game);
            var command = OpenNativeAudience(game, other);
            foreach (int choice in new[] { 7, 3, 0 })
            {
                var prompt = game.Player.Result(command)!.Interaction!;
                if (choice == 3) Equal(true, prompt.Spec.Prompt.StartsWith("diplomacy.favor", StringComparison.Ordinal));
                if (accepted) Equal(true, game.Player.Reply(prompt.Id, choice).Accepted);
                WithRestoredNativeOwnerState(RoundTripNativeOwner(game.CaptureNativeScenarioOwner()), (restored, target) =>
                {
                    SameGovernmentOwners(game, runtime, restored.Game, target, command);
                    if (accepted) { Equal(true, game.AdvanceOne()); Equal(true, restored.Game.AdvanceOne()); }
                    else
                    {
                        Equal(false, restored.Game.AdvanceOne()); Equal(prompt, restored.Game.Player.Result(command)!.Interaction);
                        ForeignReply(game, command, choice); ForeignReply(restored.Game, command, choice);
                    }
                    SameGovernmentOwners(game, runtime, restored.Game, target, command);
                    Equal(game.Player.ObserveNotices(), restored.Game.Player.ObserveNotices());
                });
            }
            Equal(CommandStatus.Completed, game.Player.Result(command)!.Status);
            Equal(true, runtime.World.Map.TileAt(new(2, 2)).RevealedTo.Contains(actor));
            Equal(200, runtime.World.Civilizations[actor].Gold); Equal(300, runtime.World.Civilizations[other].Gold);
            Equal(1, game.Player.ObserveNotices()!.Items.Count(n => n.Text.StartsWith("diplomacy.maps-accepted", StringComparison.Ordinal)));
            WithReplayedNativeScenario(recording.Capture(), (_, target) => SameNativeReplayWorld(runtime, target));
        });
    }
    private static void NativeDiplomacyTextAid()
    {
        var pack = DiplomacyTextPack(); var reader = new NativeDiplomacyText(pack); var audience = new NativeAudienceText(pack);
        for (int stage = 1; stage <= 2; ++stage)
        {
            var f = new AllyHelpFixture([GreetingChoice("help/emissary/greet")]); f.Threat();
            var context = new OperationContext(f.World, f.Data.Process, f.Random, new(1, "native-help"), new(default, new(3)), default, (_, _) => { }, () => { })
            { DiplomacyText = reader.Read, AudienceText = audience.Read };
            using var core = f.Request(); using var operation = new AllyHelpOperation(core, c => new((ulong)c), _ => throw new InvalidOperationException());
            operation.Resume(context, new());
            var prompt = operation.Resume(context, new(OperationInputKind.Choice, 0)).Interaction!;
            Equal(true, prompt.Prompt.StartsWith("diplomacy.ally-request", StringComparison.Ordinal));
            if (stage == 2)
            {
                prompt = operation.Resume(context, new(OperationInputKind.Choice, 0)).Interaction!;
                Equal(true, prompt.Prompt.Contains("diplomacy.ally-bonus", StringComparison.Ordinal));
            }
            var result = operation.Resume(context, new(OperationInputKind.Cancel));
            if (stage == 1) result = operation.Resume(context, new(OperationInputKind.Cancel));
            Equal(CommandStatus.Completed, result.Status); Equal(false, core.Helped);
            Equal(10, f.World.Civilizations[1].Gold); Equal(1000, f.World.Civilizations[2].Gold); f.Random.RequireChoicesConsumed();
        }
        foreach (bool technology in new[] { false, true })
        {
            var f = new FavorFixture();
            if (technology)
            {
                f.T.Know(1, AdvanceIds.Monarchy); f.T.Know(1, 94);
                f.World.Diplomacy.BestTechnology = AdvanceIds.Monarchy; f.World.Diplomacy.SecondTechnology = 94;
                f.World.Civilizations[2].Gold = 6000;
            }
            var context = new OperationContext(f.World, f.Data.Process, f.T.T.Random, new(1, "native-favor"), new(default, new(1)), default, (_, _) => { }, () => { })
            { DiplomacyText = reader.Read };
            using var op = new DiplomaticFavorOperation(f.Favors.Begin(1, 2, new(10, 8), "favor"), c => new((ulong)c), _ => throw new InvalidOperationException());
            Equal(true, op.Resume(context, new()).Interaction!.Prompt.StartsWith("diplomacy.favor", StringComparison.Ordinal));
            Equal("diplomacy.oppose café %STRING0 ^", op.Resume(context, new(OperationInputKind.Choice, 2)).Interaction!.Prompt);
            var prompt = op.Resume(context, new(OperationInputKind.Choice, 3)).Interaction!;
            Equal(true, prompt.Prompt.Contains(technology ? "diplomacy.technology-price" : "diplomacy.gold-price", StringComparison.Ordinal));
            Equal(CommandStatus.Completed, op.Resume(context, new(OperationInputKind.Choice, 0)).Status);
            Equal(false, f.World.Civilizations[2].Treaties[3].War); Equal(false, f.World.Civilizations[2].Advances.Contains(94)); f.T.T.Random.RequireChoicesConsumed();
        }
        var choices = new List<Choice>
        {
            Choice.Create(new("V04.turn-random", "turn"), new SamplingLaw.PrimaryModulo(100), ChoiceCode.Primary(25)),
            Choice.Create(new("V04.turn-senate", "turn"), new SamplingLaw.PrimaryModulo(3), ChoiceCode.Primary(1)),
            GreetingChoice("turn/ally/1/3/emissary/greet")
        };
        var ally = new WarAllyFixture(choices); ExchangeKnowledge(ally.Grant, 2, AdvanceIds.Monarchy); ally.World.Civilizations[1].LastContactTurn[2] = -100;
        var turn = new DiplomacyTurn(ally.World, ally.Grant.Rules, ally.Aid.Random,
            new(ally.World, ally.Aid.Data.Process.Rules, ally.Aid.Random, ally.Retained.Grants), ally.Requests, new DiplomacyTurnChildren());
        var turnContext = new OperationContext(ally.World, ally.Aid.Data.Process, ally.Aid.Random, new(1, "native-war-ally"), new(default, new(2)), default, (_, _) => { }, () => { })
        { DiplomacyText = reader.Read, AudienceText = audience.Read };
        using var operationTurn = new DiplomacyTurnOperation(turn.Begin(2, "turn"), c => new((ulong)c), _ => throw new InvalidOperationException());
        operationTurn.Resume(turnContext, new());
        var offer = operationTurn.Resume(turnContext, new(OperationInputKind.Choice, 0)).Interaction!;
        Equal(true, offer.Prompt.StartsWith("diplomacy.war-alliance", StringComparison.Ordinal));
        Equal(true, offer.Prompt.Contains("diplomacy.war-payment-technology", StringComparison.Ordinal));
        Equal(CommandStatus.Completed, operationTurn.Resume(turnContext, new(OperationInputKind.Cancel)).Status);
        Equal(false, ally.World.Civilizations[1].Treaties[3].War); Equal(1000, ally.World.Civilizations[2].Gold); ally.Aid.Random.RequireChoicesConsumed();
    }
    private static void NativeDiplomacyTextFailure()
    {
        foreach (bool reachedExchange in new[] { false, true }) WithNativeDiplomacyTextOwner((game, runtime, other) =>
        {
            int actor = game.Player.Identity.Observer.Value;
            var command = OpenNativeAudience(game, other); ForeignReply(game, command, 7);
            if (reachedExchange) ForeignReply(game, command, 3);
            Equal(CommandStatus.Failed, game.Player.Result(command)!.Status);
            Equal(false, runtime.World.Map.TileAt(new(2, 2)).RevealedTo.Contains(actor));
            Equal(200, runtime.World.Civilizations[actor].Gold); Equal(300, runtime.World.Civilizations[other].Gold);
            Equal(true, runtime.World.Civilizations[actor].Treaties[other].Contact);
            var before = NativeWorldCodec.Encode(runtime.World, runtime.Process); var random = runtime.GameplayRandom.Capture();
            Equal(false, game.AdvanceOne()); Sequence(before, NativeWorldCodec.Encode(runtime.World, runtime.Process)); Equal(random, runtime.GameplayRandom.Capture());
        }, d => d["messages"]!.AsArray().Remove(d["messages"]!.AsArray().Single(m => (string?)m!["id"] ==
            (reachedExchange ? "diplomacy.maps-accepted" : "diplomacy.favor"))));
        using var runtime = new SessionRuntime(new(), new(320));
        var reader = new NativeDiplomacyText(DiplomacyTextPack(d => d["messages"]!.AsArray().Remove(d["messages"]!.AsArray().Single(m => (string?)m!["id"] == "diplomacy.treaty-agreed"))));
        OperationContext? current = null;
        var presentation = new SinglePlayerDiplomacyPresentation(() => current!, () => 3);
        var f = new SinglePlayerDiplomacyFixture(data: new(runtime.Process, runtime.World), presentation: presentation.Effects);
        DiplomaticConversationOperation? child = null;
        runtime.RegisterCommand(CommandDefinitionFor(_ => new TestContinuation((context, input) =>
        {
            current = context with { DiplomacyText = reader.Read };
            child ??= new(f.BeginConversation(), c => new((ulong)c), _ => throw new InvalidOperationException());
            return child.Resume(current, input);
        }, () => child?.Dispose())));
        runtime.BeginClientSession(new()); var player = SessionClient(runtime);
        var commandId = player.Submit(CommandRequestFor()).Correlation.Command; Equal(true, runtime.AdvanceOne());
        Equal(true, player.Reply(RequiredInteraction(player, commandId), 1).Accepted); Equal(true, runtime.AdvanceOne());
        Equal(CommandStatus.Failed, player.Result(commandId)!.Status);
        Equal(true, f.World.Civilizations[1].Treaties[2].Alliance && f.World.Civilizations[2].Treaties[1].Alliance);
        Equal(false, runtime.AdvanceOne()); f.Events.Consumed();
    }
}
