using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

/// <summary>Canonical execution receipts. Deliberately excludes wall-clock deadline values
/// and runtime IDs; recreated sessions retain semantic command/controller/target identities.</summary>
internal static partial class ReplayAudit
{
    internal static string Random(RandomContext random)
    {
        var value = random.Capture();
        if (value.Controlled is not null || value.Trace is not null)
        {
            throw new InvalidOperationException("Full-session replay requires generated RNG contexts without diagnostic choice tapes.");
        }
        // Hash logical position directly: checkpoint encoding validates by replaying every
        // preceding draw, which must not happen on every live command boundary.
        return ContentIdentity.Sha256(Encoding.UTF8.GetBytes(FormattableString.Invariant(
            $"{value.PolicyId}|{value.PolicyVersion}|{RandomPolicy.DomainLabel(value.Domain)}|{value.Context}|{value.Position.Seed}|{value.Position.Stream}|{value.Position.Draws}")));
    }
    internal static string Commands(RuntimeState state)
    {
        using var digest = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        void Text(string? text)
        {
            if (text is null)
            { digest.AppendData([0]); return; }
            digest.AppendData([1]);
            byte[] bytes = new byte[checked(text.Length * 2)];
            for (int i = 0; i < text.Length; ++i)
            {
                System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(i * 2), text[i]);
            }

            Span<byte> length = stackalloc byte[4];
            System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(length, bytes.Length);
            digest.AppendData(length);
            digest.AppendData(bytes);
        }
        void Scalar<T>(T value) where T : IFormattable => Text(value.ToString(null, CultureInfo.InvariantCulture));
        void Value(CommandValue? value)
        {
            Text(value?.Kind.ToString());
            switch (value)
            {
                case CommandValue.Integer v:
                    Scalar(v.Value);
                    break;
                case CommandValue.Boolean v:
                    Text(v.Value ? "true" : "false");
                    break;
                case CommandValue.Text v:
                    Text(v.Value);
                    break;
                case CommandValue.Civilization v:
                    Scalar(v.Value.Value);
                    break;
                case CommandValue.Unit v:
                    Scalar(v.Value.Slot.Value);
                    Scalar(v.Value.Token.Value);
                    break;
                case CommandValue.City v:
                    Scalar(v.Value.Slot.Value);
                    Scalar(v.Value.Token.Value);
                    break;
            }
        }
        void Values(OwnedList<NamedValue> values)
        {
            Scalar(values.Count);
            foreach (var entry in values)
            { Text(entry.Name); Value(entry.Value); }
        }
        Scalar(state.Commands.Count);
        foreach (var (id, record) in state.Commands.OrderBy(p => p.Key))
        {
            Scalar(id);
            if (record.PlayerActor is { } actor)
            {
                Scalar(actor.Participant.Value);
                Scalar(actor.Civilization.Value);
                Text(actor.Controller?.Value.ToString(CultureInfo.InvariantCulture));
            }
            else if (record.Scenario is { } scenario)
            { Text("scenario"); Scalar(scenario.Identity.Controller.Value); }
            else
            { Text("hotseat-round"); Scalar(record.HotseatNoticeRecipient!.Id.Value); }
            Text(record.Request.Name);
            Values(record.Request.Arguments);
            Text(record.Update.Status.ToString());
            Text(record.Update.Code);
            Values(record.Update.Result);
            Scalar(record.Effects.Count);
            foreach (var effect in record.Effects)
            { Scalar(effect.Index); Text(effect.Name); Values(effect.Values); }
            if (record.Update.Interaction is not { } interaction)
            { Text(null); continue; }
            Scalar(interaction.Id.Value);
            Scalar(interaction.Recipient.Value);
            Scalar(interaction.Observer.Value);
            var spec = interaction.Spec;
            Text(spec.Prompt);
            Value(spec.Target);
            Scalar(spec.Choices.Count);
            foreach (var choice in spec.Choices)
            {
                Scalar(choice);
            }

            // Illustration metadata is cosmetic and excluded from execution receipts.
            // Native owner records retain it exactly; legacy command audits stay stable.
            Scalar(spec.Options.Count);
            foreach (var option in spec.Options)
            { Scalar(option.Value); Text(option.Label); Text(option.Detail); }
            Text(spec.Cancellable ? "true" : "false");
            Text(spec.Deadline is null ? "none" : "deadline");
            Text(spec.DefaultChoice?.ToString(CultureInfo.InvariantCulture));
            if (spec.TextInput is { } text)
            { Text(text.Label); Text(text.InitialText); Scalar(text.MaximumLength); Scalar(text.SubmitChoice); }
            else
            {
                Text(null);
            }
        }
        return Convert.ToHexStringLower(digest.GetHashAndReset());
    }
}
