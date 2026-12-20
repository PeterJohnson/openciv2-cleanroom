using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Network;

namespace OpenCiv2.Session;

public sealed partial class NetworkTurns
{
    private int palaceAnswer;

    Func<int?> INetworkDecisions.AskPalace(string capital, PalaceEscapeChoice offer)
    {
        palaceAnswer = -1;
        PalacePacket(capital, offer, true);
        int start = GameTicks;
        return () => unchecked(GameTicks - start) < 3600 && palaceAnswer == -1 ? null : palaceAnswer;
    }

    void INetworkDecisions.PalaceMoved(string capital, PalaceEscapeChoice offer) => PalacePacket(capital, offer, false);

    private void PalacePacket(string capital, PalaceEscapeChoice offer, bool question)
    {
        SendText(offer.Owner, question ? 23 : 24, question ? Local : offer.Destination.Value, 0,
            [capital, offer.CityName, offer.Adjective], question ? offer.Cost : null);
    }

    private void ReceivePalace(ushort sender, ArgumentMessage message)
    {
        var fields = message.Arguments;
        bool question = fields[0] == 23;
        int argument = fields[3];
        if (!ReadText(message, 3, question, out var text, out int cost) ||
            (question ? !Owns(sender, argument) : (uint)argument >= World.Entities.Cities.End))
        { return; }
        if (!question)
        {
            decisions.Enqueue(() => new EventText(new(Local, new([$"The {text[2]} government has escaped to {text[1]}."])), recipient));
            return;
        }
        // No destination slot travels with the question. The private prompt only reads its name.
        var choice = new CityCaptureDecision.Palace(new(Local, default, text[1], text[2], cost));
        decisions.Enqueue(() => new PalaceQuestion(this, argument, choice));
    }

    private sealed class PalaceQuestion(NetworkTurns session, int requester, CityCaptureDecision.Palace offer) : IContinuation
    {
        private InteractionSpec? window, intelligence;
        public OperationStep Resume(OperationContext context, OperationInput input)
        {
            if (CityCaptureInteraction.Reply(offer, input) is not { } reply)
            {
                var prompt = CityCaptureInteraction.Prompt(context, offer, session.recipient, session.presentation.Capture,
                    ref window, ref intelligence);
                return new(CommandStatus.AwaitingInteraction, Interaction: prompt);
            }
            session.SendDecision(requester, 119, [reply.Selected, 0, 0, 0, 0, 0]);
            return new();
        }
        public void Dispose() { }
    }
}
