using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // N01 §9: authored local passwords, real flag publication and explicit prompt outputs.
    private static void PasswordChangeBranches()
    {
        foreach (bool existing in new[] { false, true })
        {
            var world = new GameState(new());
            world.Multiplayer.Saved.Passwords = new(Enumerable.Range(0, 8).Select(c => c == 2 ? "Other" : c == 1 && existing ? "Old" : ""));
            int stops = 0, resumes = 0;
            var change = new LocalPasswordChange(world, 1, () => ++stops, () => ++resumes);
            Equal(existing ? LocalPasswordChangePhase.OldPassword : LocalPasswordChangePhase.NewPassword, change.Phase);
            Throws<ArgumentException>(() => change.Reply(true));
            Throws<ArgumentException>(() => change.Reply(true, new string('x', 32)));
            Equal(1, stops); Equal(0, resumes);
            change.Reply(false);
            Equal(LocalPasswordChangePhase.Completed, change.Phase); Equal(1, resumes);
            Equal(existing ? "Old" : "", world.Multiplayer.Saved.Passwords[1]);
            Equal(existing, world.Multiplayer.Passwords.Present[1]); Equal(false, world.Multiplayer.Passwords.Pending[1]);
            Equal(true, world.Multiplayer.Passwords.Present[2]); Equal(true, world.Multiplayer.Passwords.Pending[2]);
            Throws<InvalidOperationException>(() => change.Reply(true, "Late"));
        }
        var w = new GameState(new());
        w.Multiplayer.Saved.Passwords = new(Enumerable.Repeat("Old", 8));
        int resumed = 0;
        var wrong = new LocalPasswordChange(w, 1, () => { }, () => ++resumed);
        wrong.Reply(true, "old");
        Equal(LocalPasswordChangePhase.IncorrectPassword, wrong.Phase); Equal(0, resumed);
        wrong.Reply(true);
        Equal(1, resumed); Equal("Old", w.Multiplayer.Saved.Passwords[1]);
        var cancelNew = new LocalPasswordChange(w, 1, () => { }, () => ++resumed);
        cancelNew.Reply(true, "Old"); cancelNew.Reply(false);
        Equal("Old", w.Multiplayer.Saved.Passwords[1]); Equal(2, resumed);
        var changeNew = new LocalPasswordChange(w, 1, () => { }, () => ++resumed);
        changeNew.Reply(true, "Old"); changeNew.Reply(true, "New");
        Equal("New", w.Multiplayer.Saved.Passwords[1]); Equal(LocalPasswordChangePhase.PasswordChanged, changeNew.Phase); Equal(2, resumed);
        changeNew.Reply(false); // Dismissing the confirmation retains the accepted edit.
        Equal(3, resumed); Equal(true, w.Multiplayer.Passwords.Present[1]); Equal(false, w.Multiplayer.Passwords.Pending[1]);
        var clear = new LocalPasswordChange(w, 1, () => { }, () => ++resumed);
        clear.Reply(true, "New"); clear.Reply(true, "");
        Equal(4, resumed); Equal(LocalPasswordChangePhase.Completed, clear.Phase);
        Equal("", w.Multiplayer.Saved.Passwords[1]); Equal("Old", w.Multiplayer.Saved.Passwords[2]);
        Equal(false, w.Multiplayer.Passwords.Present[1]); Equal(false, w.Multiplayer.Passwords.Pending[1]);
    }

    private static void HotseatOwnerPasswordChange()
    {
        using var f = new HotseatOwnerFixture(); var game = f.Start()!;
        Throws<InvalidOperationException>(() => game.BeginPasswordChange());
        PumpHotseatOwner(game, () => game.CanSave);
        var client = game.Player!; var automation = game.Bind(ControllerKind.Automation);
        int stops = f.Stops, resumes = f.Resumes;
        var prompt = game.BeginPasswordChange();
        Equal(1, prompt.Civilization.Value); Equal(LocalPasswordChangePhase.NewPassword, prompt.Phase);
        Equal(false, game.CanSave); Equal(true, game.Busy); Equal(false, game.NeedsInput); Equal(false, game.AdvanceOne());
        Equal(stops + 1, f.Stops); Equal(resumes, f.Resumes);
        Equal(CommandStatus.Rejected, automation.Submit(new(LocalGameplaySession.EndTurn, new([]))).Status);
        Throws<InvalidOperationException>(() => game.Bind(ControllerKind.Scripted));
        Throws<InvalidOperationException>(() => game.BeginPasswordChange());
        Throws<ArgumentException>(() => game.AnswerPasswordChange(prompt, true));
        Equal(prompt, game.PendingPasswordChange);
        game.AnswerPasswordChange(prompt, true, "Secret");
        Throws<InvalidOperationException>(() => game.AnswerPasswordChange(prompt, true, "Overwrite"));
        Equal(LocalPasswordChangePhase.PasswordChanged, game.PendingPasswordChange!.Phase);
        game.AnswerPasswordChange(game.PendingPasswordChange, true);
        Equal(true, game.CanSave); Equal(client, game.Player); Equal(resumes + 1, f.Resumes);
        Equal("Secret", f.Runtime.World.Multiplayer.Saved.Passwords[1]);
        Equal(false, f.Runtime.World.Multiplayer.Passwords.Pending[1]);
        Equal(CoreSaveStatus.Success, game.SaveClassic("protected.HOT", f.Shared.Storage));
        var saved = ClassicFiles.DecodeStoredSave(f.Shared.Files["protected.HOT"]);
        Equal("Secret", PasswordConversion.Decode(saved.Multiplayer!.EncodedPasswords)[1]);
        prompt = game.BeginPasswordChange();
        game.AnswerPasswordChange(prompt, true, "secret");
        Equal(LocalPasswordChangePhase.IncorrectPassword, game.PendingPasswordChange!.Phase);
        game.AnswerPasswordChange(game.PendingPasswordChange, true);
        Equal("Secret", f.Runtime.World.Multiplayer.Saved.Passwords[1]); Equal(true, game.CanSave);
        prompt = game.BeginPasswordChange(); game.AnswerPasswordChange(prompt, true, "Secret");
        game.AnswerPasswordChange(game.PendingPasswordChange!, true, "");
        Equal("", f.Runtime.World.Multiplayer.Saved.Passwords[1]); Equal(false, f.Runtime.World.Multiplayer.Passwords.Present[1]);
        Equal(true, client.Submit(new(LocalGameplaySession.EndTurn, new([]))).Status != CommandStatus.Rejected);
    }
}
