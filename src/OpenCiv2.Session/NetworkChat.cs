using System.Text;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Network;

namespace OpenCiv2.Session;

/// <summary>P07 §21 and N02 kind 104. Private history and filters belong to one desktop.</summary>
public sealed class NetworkChat
{
    private readonly SessionRuntime runtime;
    private readonly NetworkLobby lobby;
    private readonly MessageInbox inbox;
    private readonly NetworkParley parley;
    private readonly bool[] muted = new bool[8];
    private int Local => runtime.World.Multiplayer.LocalHuman;
    public bool Anonymous { get; set; }
    public bool MuteAnonymous { get; set; }
    public string History { get; private set; } = "";
    public int Unread { get; private set; }
    public bool AutoOpen { get; private set; }
    public bool Open { get; private set; }

    internal NetworkChat(SessionRuntime runtime, NetworkLobby lobby, MessageInbox inbox, NetworkParley parley)
    {
        this.parley = parley;
        this.runtime = runtime;
        this.lobby = lobby;
        this.inbox = inbox;
    }

    private string Name(int player) => player == 0 ? "Anonymous" :
        CivilizationText.Title(runtime.World, runtime.Process.Rules, player) + " " +
        CivilizationText.Leader(runtime.World, runtime.Process.Rules, player);

    private bool AllCivilizations => runtime.World.Globals.WonderCity[WonderIds.UnitedNations] != BuildingQueries.Unbuilt
            || BuildingQueries.HasWonder(runtime.World, runtime.Process.Rules.Definitions, Local, WonderIds.MarcoPolo)
            || runtime.World.Globals.Status.Scored;

    public IEnumerable<(int Civilization, string Name)> Contacts()
    {
        var world = runtime.World;
        bool all = AllCivilizations || world.Multiplayer.Saved.ChatFromStart;
        for (int i = 1; i <= 7; i++)
        {
            if (i != Local && world.Globals.CivsAlive.Contains(i) && world.Globals.HumanPlayers.Contains(i)
                && (all || world.Civilizations[i].Treaties[Local].Contact))
            {
                yield return (i, Name(i));
            }
        }
    }

    public bool Show()
    {
        AutoOpen = false;
        if (!Contacts().Any())
        {
            return false;
        }
        Open = true;
        Unread = 0;
        return true;
    }

    private int capacity = 8192, adjective = 1, ruler = 1;
    private readonly int[] offsets = new int[3];
    private Func<int, int, (string Text, int Next)?>? readMacro;
    private Action<string>? log;
    public bool SaveOnClose { get; set; }

    public void Configure(int size, Func<int, string>? read, Action<string> write,
        Func<int, int, (string Text, int Next)?> macro, bool newGame = false, bool firstSession = false)
    {
        capacity = Math.Clamp(size, 8192, 57344);
        var preferences = runtime.Process.MultiplayerPreferences;
        bool clear = newGame && preferences.ClearChatNewGame || firstSession && preferences.ClearChatBoot;
        History = clear ? "" : read?.Invoke(capacity) ?? "";
        log = write;
        readMacro = macro;
    }

    public void LogSession() => log?.Invoke(History);

    public void Close()
    {
        if (Open && SaveOnClose)
        {
            Clear();
            LogSession();
        }
        Open = false;
    }

    public string? Macro(int command)
    {
        var world = runtime.World;
        bool all = AllCivilizations;
        if (command is >= 690 and <= 692)
        {
            ref int offset = ref offsets[command - 690];
            var line = readMacro?.Invoke(command - 689, offset);
            offset = line?.Next ?? 0;
            return offset == 0 ? null : line?.Text;
        }
        if (command is not (688 or 689))
        { return ""; }
        ref int selector = ref (command == 688 ? ref adjective : ref ruler);
        int attempts = 0;
        while (attempts < 8 && selector != Local && !all &&
            !(world.Multiplayer.Saved.ChatFromStart && world.Globals.HumanPlayers.Contains(selector)) &&
            !world.Civilizations[selector].Treaties[Local].Contact)
        {
            attempts++;
            selector = selector == 7 ? 1 : selector + 1;
        }
        if (attempts == 8)
        { return null; }
        string prefix = command == 689 ? CivilizationText.Title(world, runtime.Process.Rules, selector) + " " : "";
        int id = selector++;
        string text = command == 688 ? CivilizationText.Adjective(world, runtime.Process.Rules, id)
            : CivilizationText.Leader(world, runtime.Process.Rules, id);
        if (selector == 8)
        { selector = 1; }
        return prefix + text + " ";
    }

    public void Clear() => History = "";
    public void Mute(int player, bool value) => muted[player] = value;
    public bool Muted(int player) => muted[player];

    private void Append(string label, string text)
    {
        string line = (History.Length == 0 ? "" : "\r\n") + $"{label} ({runtime.World.Globals.Year}): {text}";
        if (capacity - History.Length - 1 < line.Length + 1)
        {
            int offset = Math.Min(line.Length + 1, History.Length);
            while (offset < History.Length && History[offset] is not ('\r' or '\n'))
            {
                offset++;
            }
            while (offset < History.Length && History[offset] is '\r' or '\n')
            {
                offset++;
            }
            History = History[offset..];
        }
        History += line;
    }

    private static bool Valid(string text) => text.Length is > 0 and <= 256 && !text.Any(c => c is '\0' or > '\xff');

    public bool SendParley(string text)
    {
        if (!parley.InDialogue || !Valid(text))
        { return false; }
        int peer = parley.Other;
        Append("To " + Name(peer), text);
        Deliver(peer, Local, peer, false, text);
        Forward(peer, Local, peer, text);
        return true;
    }

    public bool Send(IEnumerable<int> selected, string text)
    {
        if (!Valid(text))
        {
            return false;
        }
        var targets = Contacts().Where(c => selected.Contains(c.Civilization)).ToArray();
        if (targets.Length == 0)
        {
            return false;
        }
        Append("To " + string.Join(", ", targets.Select(c => c.Name)), text);
        foreach (var (target, _) in targets)
        {
            int sender = Anonymous ? 0 : Local;
            Deliver(target, sender, target, false, text);
            Forward(target, sender, target, text);
        }
        return true;
    }

    private void Forward(int excluded, int sender, int target, string text)
    {
        var world = runtime.World;
        for (int i = 1; i <= 7; i++)
        {
            if (i != excluded && i != Local && world.Globals.HumanPlayers.Contains(i)
                && world.Civilizations[i].Treaties[Local].SpyChat)
            {
                Deliver(i, sender, target, true, text);
            }
        }
    }

    private void Deliver(int recipient, int sender, int target, bool intercepted, string text)
    {
        int index = lobby.Mappings[recipient];
        if (index < 0 || index >= lobby.Players.Count || lobby.Players[index] is not { Active: 1 } player
            || player.Civilization != recipient)
        {
            return;
        }
        inbox.Send(checked((ushort)player.Connection), Messages.EncodeArguments(104,
            [sender, target, intercepted ? 1 : 0, 0, 0, 0], Encoding.Latin1.GetBytes(text + "\0"), 0));
    }

    internal void Receive(ArgumentMessage message)
    {
        int sender = message.Arguments[0], target = message.Arguments[1];
        bool intercepted = (message.Arguments[2] & 255) != 0;
        if (sender is < 0 or > 7 || target is < 1 or > 7 || sender == 0 && MuteAnonymous ||
            !intercepted && muted[sender] && (!parley.InDialogue || parley.Other != sender))
        {
            return;
        }
        var payload = message.Payload.ToArray();
        int length = Array.IndexOf(payload, (byte)0);
        if (length is < 0 or > 256)
        {
            return;
        }
        string text = Encoding.Latin1.GetString(payload, 0, length);
        Forward(sender, sender, target, text);
        Append(intercepted ? $"Intercepted {Name(sender)} to {Name(target)}" : "From " + Name(sender), text);
        if (!Open)
        {
            Unread = unchecked(Unread + 1);
            AutoOpen = !parley.InDialogue;
        }
    }
}
