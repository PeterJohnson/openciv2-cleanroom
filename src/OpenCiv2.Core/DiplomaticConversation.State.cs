using OpenCiv2.Base;
using OpenCiv2.Contracts;

namespace OpenCiv2.Core;

public enum ConversationPhase
{
    Initial, Emissary, Greeting, MenuEntry, Menu, Favor, Gift, Proposal, AfterChild,
    Cleanup, CleanupCount, Reset, Intelligence, Tutorial, Completed
}
/// <summary>Conversation locals, prepared menu and supported actual children. The matching
/// world retains live request counts and post-reset diplomacy workspace reads.</summary>
public sealed record DiplomaticConversationState(int Actor, int Other, bool PlayerInitiated, MapPoint? Focus,
    AudienceConclusion Opening, string Call, bool CleanupOnly, ConversationPhase Phase, int Round,
    bool Ended, OwnedList<string> PresentationFailures)
{
    public DiplomaticConversationDecision.Menu? Menu { get; init; }
    public EmissaryReceptionState? Emissary { get; init; }
    public DiplomaticGiftState? Gift { get; init; }
    public DiplomaticFavorState? Favor { get; init; }
    public DiplomaticProposalState? Proposal { get; init; }
}
public sealed partial class DiplomaticConversation
{
    private static bool CheckpointPhase(ConversationPhase phase) => phase is ConversationPhase.Initial
        or ConversationPhase.Emissary or ConversationPhase.Menu or ConversationPhase.Gift or ConversationPhase.Favor or ConversationPhase.Proposal
        or ConversationPhase.CleanupCount or ConversationPhase.Intelligence or ConversationPhase.Completed;
    public Operation Restore(DiplomaticConversationState saved)
    {
        ValidateState(saved);
        return new(this, saved.Actor, saved.Other, saved.PlayerInitiated, saved.Focus, saved.Opening, saved.Call, saved.CleanupOnly, saved);
    }
    public static void ValidateState(DiplomaticConversationState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        if (saved.Actor is < 0 or >= EntityLimits.Civilizations || saved.Other is < 0 or >= EntityLimits.Civilizations
            || saved.Opening is null || string.IsNullOrEmpty(saved.Call) || !CheckpointPhase(saved.Phase) || saved.Round < 0
            || saved.CleanupOnly != (saved.Focus is null) || saved.Opening.Ended && !saved.Ended
            || saved.CleanupOnly && (saved.Round != 0 || saved.Ended != saved.Opening.Ended
                || saved.Phase is ConversationPhase.Menu or ConversationPhase.Emissary or ConversationPhase.Gift or ConversationPhase.Favor or ConversationPhase.Proposal)
            || saved.PresentationFailures is null || saved.PresentationFailures.Any(message => message is null)
            || (saved.Phase == ConversationPhase.Menu) != (saved.Menu is not null)
            || (saved.Phase == ConversationPhase.Emissary) != (saved.Emissary is not null)
            || (saved.Phase == ConversationPhase.Gift) != (saved.Gift is not null)
            || (saved.Phase == ConversationPhase.Favor) != (saved.Favor is not null)
            || (saved.Phase == ConversationPhase.Proposal) != (saved.Proposal is not null)
            || saved.Phase == ConversationPhase.CleanupCount && !saved.Opening.Conceded && !saved.Opening.Hostile
            || saved.Phase is ConversationPhase.Initial or ConversationPhase.Emissary && (saved.Round != 0 || saved.Ended != saved.Opening.Ended)
            || saved.Phase == ConversationPhase.Initial && saved.PresentationFailures.Count != 0)
        { throw new ArgumentException("Invalid conversation checkpoint"); }
        if (saved.Menu is { } menu && (menu.Recipient != saved.Actor || menu.Partner is null || menu.Partner.Civilization != saved.Other
            || menu.Partner.Plural is null || menu.Partner.Adjective is null || menu.Options is null || menu.Options.Count is < 3 or > 9
            || menu.Options[0] != 0 || menu.Options[^2] != 7 || menu.Options[^1] != 8
            || menu.Options.Any(option => option is < 0 or > 8) || !menu.Options.SequenceEqual(menu.Options.Distinct().Order())))
        { throw new ArgumentException("Invalid retained conversation menu"); }
        if (saved.Emissary is { } emissary)
        {
            EmissaryReception.ValidateState(emissary);
            if (!saved.Opening.NoContact || emissary.Actor != saved.Actor || emissary.Counterpart != saved.Other
                || emissary.Focus != saved.Focus || emissary.Call != saved.Call + "/emissary" || emissary.Accepted is not null || emissary.Pending is null)
            { throw new ArgumentException("Invalid conversation emissary child"); }
        }
        if (saved.Gift is { } gift)
        {
            DiplomaticGifts.ValidateState(gift);
            if (saved.Round < 1 || gift.Actor != saved.Actor || gift.Other != saved.Other
                || gift.Call != saved.Call + "/round-" + (saved.Round - 1) + "/gift" || gift.Phase is GiftPhase.Initial or GiftPhase.Completed)
            { throw new ArgumentException("Invalid conversation gift child"); }
        }
        if (saved.Favor is { } favor)
        {
            DiplomaticFavors.ValidateState(favor);
            if (saved.Round < 1 || favor.Actor != saved.Actor || favor.Other != saved.Other || favor.Focus != saved.Focus
                || favor.Call != saved.Call + "/round-" + (saved.Round - 1) + "/favor" || favor.Phase is FavorPhase.Initial or FavorPhase.Completed)
            { throw new ArgumentException("Invalid conversation favor child"); }
        }
        if (saved.Proposal is { } proposal)
        {
            DiplomaticProposals.ValidateState(proposal);
            if (saved.Round < 1 || proposal.Actor != saved.Actor || proposal.Other != saved.Other
                || proposal.Call != saved.Call + "/round-" + (saved.Round - 1) + "/proposal"
                || proposal.Phase is DiplomaticProposalPhase.Initial or DiplomaticProposalPhase.Completed)
            { throw new ArgumentException("Invalid conversation proposal child"); }
        }
    }
    public sealed partial class Operation
    {
        public bool CanCapture => !disposed && !faulted && !advancing && CheckpointPhase(phase)
            && a is >= 0 and < EntityLimits.Civilizations && b is >= 0 and < EntityLimits.Civilizations
            && (emissary?.CanCapture ?? true) && (gift?.CanCapture ?? true) && (favor?.CanCapture ?? true) && (proposal?.CanCapture ?? true);
        public DiplomaticConversationState Capture()
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (!CanCapture)
            { throw new InvalidOperationException("Conversation has no supported checkpoint boundary"); }
            var saved = new DiplomaticConversationState(a, b, player, focus, opening, call, cleanupOnly, phase, round,
                ended, new(failures.Select(error => error.Message)))
            {
                Menu = Pending as DiplomaticConversationDecision.Menu,
                Emissary = emissary?.Capture(),
                Gift = gift?.Capture(),
                Favor = favor?.Capture(),
                Proposal = proposal?.Capture()
            };
            ValidateState(saved);
            return saved;
        }
        private void RestoreSaved(DiplomaticConversationState saved)
        {
            phase = saved.Phase;
            round = saved.Round;
            ended = saved.Ended;
            failures.AddRange(saved.PresentationFailures.Select(message => new InvalidOperationException(message)));
            Pending = saved.Menu;
            if (saved.Emissary is { } retainedEmissary)
            {
                emissary = parent.Emissaries.Restore(retainedEmissary);
                Pending = new DiplomaticConversationDecision.Emissary(emissary.Pending!);
            }
            if (saved.Gift is { } retainedGift)
            {
                gift = parent.Gifts.Restore(retainedGift);
                Pending = gift.Pending is { } pending ? new DiplomaticConversationDecision.Gift(pending) { Partner = b } : null;
            }
            if (saved.Favor is { } retainedFavor)
            {
                favor = parent.Favors.Restore(retainedFavor);
                Pending = favor.Pending is { } pending ? new DiplomaticConversationDecision.Favor(pending) { Partner = b } : null;
            }
            if (saved.Proposal is { } retainedProposal)
            {
                proposal = parent.Proposals.Restore(retainedProposal);
                Pending = proposal.Pending is { } pending ? new DiplomaticConversationDecision.Proposal(pending) : null;
            }
            if (phase == ConversationPhase.Intelligence)
            { Pending = new DiplomaticConversationDecision.Intelligence(new(a, b)); }
        }
    }
}
