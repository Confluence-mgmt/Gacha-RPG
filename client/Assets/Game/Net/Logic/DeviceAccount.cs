using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Game.Contracts;

namespace Game.Net
{
    public enum SecretState
    {
        Found,

        /// <summary>This phone never had one, as far as the storage knows.</summary>
        None,

        /// <summary>It cannot be read now, for example because the phone is locked. It is not gone.</summary>
        Later,

        /// <summary>It was there and cannot be read ever again: the system has lost its key, or the files of an older version came out of a backup without it.</summary>
        Lost,
    }

    /// <summary>What the secure storage says. Why is for the log, never the secret itself.</summary>
    public readonly struct SecretRead
    {
        public SecretRead(SecretState state, byte[]? secret = null, string why = "")
        {
            State = state;
            Secret = secret;
            Why = why;
        }

        public SecretState State { get; }
        public byte[]? Secret { get; }
        public string Why { get; }

        public static SecretRead Found(byte[] secret) => new SecretRead(SecretState.Found, secret);
    }

    /// <summary>
    /// The secure storage of the phone: Keychain or Keystore. Neither method may throw. When in doubt the answer is Later: that
    /// costs the player a try, while None and Lost lead to a new account.
    /// </summary>
    public interface ISecretStore
    {
        SecretRead Read();

        /// <param name="replace">
        /// False: refuse when there is one already. True: the new one takes its place in one step, so that wherever the app ends one of the two is whole. The
        /// old one goes only when the player agreed, or when all its keys are in the new one too.
        /// </param>
        /// <returns>Null when it is saved, otherwise the reason for the log.</returns>
        string? Save(byte[] secret, bool replace);

        /// <summary>What lies there cannot be read. It gets a name of its own and stays on the phone, so that nothing is written over it: the keys of other accounts may be in it.</summary>
        /// <returns>Null when that place is free now, otherwise the reason for the log. Then nothing has changed.</returns>
        string? SetAsideUnreadable();
    }

    /// <summary>
    /// The account of this phone. Whoever has the secret has the account, and there is only this one copy. So a new one is made
    /// only on a phone that never had an account, or when the player asked for it. A phone can also have the keys of accounts that were
    /// set aside: MoveAccount/README.md.
    /// </summary>
    public sealed class DeviceAccount
    {
        public const int SecretBytes = 32;

        /// <summary>So many accounts can be set aside. After that nobody switches to a further one: no key is ever thrown away for another.</summary>
        public const int MostAside = 8;

        private readonly ISecretStore _store;
        private readonly string _note;
        private readonly Action<string> _report;
        private readonly Func<string?> _oldNote;
        private KeyRing? _ring;

        /// <param name="noteFile">
        /// Holds the player's id: no secret, but the proof that there was an account on this phone, should the phone lose its key. It lies with the other
        /// files of the app (Game.App.PhoneFolder), which are in no backup: a new phone starts clean, as a new guest.
        /// </param>
        /// <param name="oldNote">The same file of an older version, as long as it could not be moved and still counts (PhoneFolder.OldAccountNote). Null: there is none.</param>
        public DeviceAccount(ISecretStore store, string noteFile, Action<string> report, Func<string?>? oldNote = null)
        {
            _store = store;
            _note = noteFile;
            _report = report;
            _oldNote = oldNote ?? (() => null);
        }

        /// <summary>Another key is the one in use now, and lies safely on the phone. Nothing else of the switch is done yet: StartFlow does it, also after a crash.</summary>
        public event Action? Switched;

        /// <summary>The player this phone had, if the note can be read. After a switch the one it has to have.</summary>
        public Guid? KnownPlayer => Expected ?? Noted;

        /// <summary>The key in use was switched to, and what lies on the phone is still that of the account before.</summary>
        public bool IsArriving => Expected is { } player && Noted != player;

        /// <summary>The accounts that were set aside on this phone, as last read. The newest first.</summary>
        public IReadOnlyList<PhoneKey> Aside => _ring?.Aside.Reverse().ToArray() ?? Array.Empty<PhoneKey>();

        /// <summary>A key that was made for a switch or a sign-in, and nobody has heard yet what came of it.</summary>
        public NextKey? Next => _ring?.Next;

        private Guid? Expected => _ring?.Current is { } current && current.Player != Guid.Empty ? current.Player : (Guid?)null;

        private Guid? Noted
        {
            get
            {
                try { return NoteFile() is { } file && Guid.TryParse(File.ReadAllText(file).Trim(), out var id) ? id : (Guid?)null; }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return null; }
            }
        }

        private string? NoteFile() => File.Exists(_note) ? _note : _oldNote() is { } old && File.Exists(old) ? old : null;

        /// <summary>No account was ever on this phone, as far as it knows. False when in doubt. It makes nothing.</summary>
        public bool IsNew() => Look() is var read && (read.State == SecretState.None || read.State == SecretState.Found && _ring!.Current == null) && NoteFile() == null;

        /// <summary>The secret of this phone. The very first time it makes one. Never None.</summary>
        public SecretRead Open()
        {
            var read = Look();
            if (read.State == SecretState.Found && _ring!.Current == null) read = new SecretRead(SecretState.None);
            if (read.State == SecretState.None) read = NoteFile() != null ? new SecretRead(SecretState.Lost, null, "a note of an account, but no secret") : Make(_ring != null);
            if (read.State != SecretState.Found) _report($"device secret: {read.State}, {read.Why}");
            return read;
        }

        /// <summary>Only after the player was told that the old account cannot be opened here, and chose this.</summary>
        /// <param name="gaveUp">The player also wants it when the phone says "later" once more: it has said so again and again.</param>
        public SecretRead StartAnew(bool gaveUp = false)
        {
            // Asked once more: between the question and the press the old one may have come back.
            var read = Open();
            if (read.State != SecretState.Lost && !(gaveUp && read.State == SecretState.Later)) return read;
            var there = Look().State;
            if (there == SecretState.Found && _ring!.Current != null) return Open(); // now it did
            return there == SecretState.Found || there == SecretState.None || IsFree() ? Make(true) : new SecretRead(SecretState.Later, null, "what cannot be read stays in the way");
        }

        /// <summary>After a login.</summary>
        public void Remember(Guid player)
        {
            if (Noted != player || !File.Exists(_note))
            {
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(_note)!);
                    File.WriteAllText(_note, player.ToString());
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { _report("could not write the note of the account: " + e.GetType().Name); }
            }
            // The switch is through. Not while the note still names the account before: then the next start has to finish it.
            if (Expected != null && (NoteFile() == null || Noted == player) && Look().State == SecretState.Found && Expected != null) Keep(new KeyRing(new PhoneKey(_ring!.Current!.Secret, Guid.Empty), _ring.Next, _ring.Aside));
        }

        /// <summary>
        /// The account is deleted: the phone forgets whose it was. The secret stays. It opens nothing of the old account any more, and
        /// by it the server knows this phone, so that deleting is no way to another age (server/Game.Server/Privacy/README.md).
        /// </summary>
        /// <returns>False: it is still there.</returns>
        public bool Forget()
        {
            if (Expected != null)
            {
                if (Look().State != SecretState.Found) return false;
                if (Expected != null && !Keep(new KeyRing(new PhoneKey(_ring!.Current!.Secret, Guid.Empty), null, _ring.Aside))) return false;
            }
            try
            {
                File.Delete(_note);
                return true;
            }
            catch (DirectoryNotFoundException) { return true; }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                _report("could not remove the note of the account: " + e.GetType().Name);
                return false;
            }
        }

        // ---- another account on this phone. Each step is one change of the secure storage: before it the phone is as it was, after it as it shall be.

        /// <summary>
        /// The key for a sign-in on a phone without an account, on the phone before the server hears of it. When one lies there from a try before, it is that
        /// one: the server may know it already. Null: the phone does not keep it now.
        /// </summary>
        public NextKey? NextForSignIn()
        {
            var read = Look();
            if (read.State == SecretState.Later || read.State == SecretState.Lost && !IsFree()) return null;
            if (_ring?.Next is { } there && there.Player == Guid.Empty) return there;
            var next = new NextKey(Fresh());
            return Keep(new KeyRing(_ring?.Current, next, _ring?.Aside)) ? next : null;
        }

        /// <summary>
        /// The key for going on with another account, always a fresh one: one that the server remembers from before is refused. Null: the phone does
        /// not keep it now, or MostAside is reached.
        /// </summary>
        public NextKey? NextForSwitch(Guid player, Guid choiceId, PlayerAgeBand? phoneSays, int tag, string name)
        {
            if (Look().State != SecretState.Found || _ring!.Current == null || _ring.Aside.Count >= MostAside) return null;
            var next = new NextKey(Fresh(), player, Guid.NewGuid(), choiceId, phoneSays, tag, name);
            return Keep(new KeyRing(_ring.Current, next, _ring.Aside)) ? next : null;
        }

        /// <summary>The server said that nothing came of it.</summary>
        public void DropNext()
        {
            if (Look().State == SecretState.Found && _ring!.Next != null) Keep(new KeyRing(_ring.Current, null, _ring.Aside));
        }

        /// <summary>The server took the next key: it opens this player from now on. The key in use until now is set aside.</summary>
        /// <returns>False: the phone does not write now. Everything is as before, and the next start tries again.</returns>
        public bool Arrive(Guid player, long nowMs)
        {
            if (Look().State != SecretState.Found || !(_ring!.Next is { } next)) return false;
            var aside = _ring.Aside.Where(k => k.Player != player && k.Player != next.Player).ToList();
            if (_ring.Current is { } before && next.Player != player) aside.Add(new PhoneKey(before.Secret, next.Player, next.Tag, next.Name, nowMs));
            return SwitchTo(new KeyRing(new PhoneKey(next.Secret, player), null, aside));
        }

        /// <summary>Back to an account that was set aside. The one of now is set aside for it.</summary>
        /// <param name="to">Out of Aside.</param>
        /// <param name="player">Who plays now, with tag and name.</param>
        /// <returns>False: the phone does not write now. Everything is as before.</returns>
        public bool GoBack(Guid to, Guid player, int tag, string name, long nowMs)
        {
            if (Look().State != SecretState.Found || !(_ring!.Current is { } before) || !(_ring.Aside.FirstOrDefault(k => k.Player == to) is { } back)) return false;
            var aside = _ring.Aside.Where(k => k.Player != to && k.Player != player).Append(new PhoneKey(before.Secret, player, tag, name, nowMs)).ToArray();
            return SwitchTo(new KeyRing(new PhoneKey(back.Secret, to), null, aside));
        }

        private bool SwitchTo(KeyRing ring)
        {
            if (!Keep(ring)) return false;
            Switched?.Invoke();
            return true;
        }

        /// <summary>It counts only when it can be read back. Otherwise the player would play on an account that is gone tomorrow.</summary>
        private SecretRead Make(bool replace)
        {
            var secret = Fresh();
            var ring = new KeyRing(new PhoneKey(secret, Guid.Empty), null, _ring?.Aside);
            return Keep(ring, replace, out var why) ? SecretRead.Found(secret) : new SecretRead(SecretState.Later, null, why);
        }

        /// <summary>Before a new piece takes the place of one that cannot be read.</summary>
        private bool IsFree()
        {
            if (!(_store.SetAsideUnreadable() is { } problem)) return true;
            _report("device secret: " + problem);
            return false;
        }

        private static byte[] Fresh()
        {
            var secret = new byte[SecretBytes];
            using (var random = RandomNumberGenerator.Create()) random.GetBytes(secret);
            return secret;
        }

        private bool Keep(KeyRing ring)
        {
            if (Keep(ring, true, out var why)) return true;
            _report("device secret: " + why);
            return false;
        }

        private bool Keep(KeyRing ring, bool replace, out string why)
        {
            var bytes = ring.Write();
            why = "";
            if (_store.Save(bytes, replace) is { } problem) why = "not saved: " + problem;
            else
            {
                var back = _store.Read();
                if (back.State != SecretState.Found || !back.Secret.AsSpan().SequenceEqual(bytes)) why = "saved, but it reads differently: " + back.State;
            }
            if (why.Length > 0) return false;
            _ring = ring;
            return true;
        }

        /// <summary>What lies in the storage now. Everybody who writes looks first, or an older picture of it could take a key away. The secret in the answer is that of the key in use, or null when there is only a next one.</summary>
        private SecretRead Look()
        {
            var read = _store.Read();
            if (read.State != SecretState.Later) _ring = read.State == SecretState.Found ? KeyRing.Read(read.Secret) : null;
            return read.State != SecretState.Found ? read : _ring == null ? new SecretRead(SecretState.Lost, null, "wrong length") : new SecretRead(SecretState.Found, _ring.Current?.Secret);
        }
    }
}
