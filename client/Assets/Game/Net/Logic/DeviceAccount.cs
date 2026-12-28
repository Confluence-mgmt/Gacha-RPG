using System;
using System.IO;
using System.Security.Cryptography;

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

        /// <param name="replace">False: refuse when there is one already. True only after the player agreed.</param>
        /// <returns>Null when it is saved, otherwise the reason for the log.</returns>
        string? Save(byte[] secret, bool replace);
    }

    /// <summary>
    /// The account of this phone. Whoever has the secret has the account, and there is only this one copy. So a new one is made
    /// only on a phone that never had an account, or when the player asked for it.
    /// </summary>
    public sealed class DeviceAccount
    {
        public const int SecretBytes = 32;

        private readonly ISecretStore _store;
        private readonly string _note;
        private readonly Action<string> _report;

        /// <param name="noteFile">
        /// Holds the player's id: no secret, but the proof that there was an account on this phone, should the phone lose its key. It lies with the other
        /// files of the app (Game.App.PhoneFolder), which are in no backup: a new phone starts clean, as a new guest.
        /// </param>
        public DeviceAccount(ISecretStore store, string noteFile, Action<string> report)
        {
            _store = store;
            _note = noteFile;
            _report = report;
        }

        /// <summary>The player this phone had, if the note can be read.</summary>
        public Guid? KnownPlayer
        {
            get
            {
                try { return File.Exists(_note) && Guid.TryParse(File.ReadAllText(_note).Trim(), out var id) ? id : (Guid?)null; }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return null; }
            }
        }

        /// <summary>The secret of this phone. The very first time it makes one. Never None.</summary>
        public SecretRead Open()
        {
            var read = Checked(_store.Read());
            if (read.State == SecretState.None) read = File.Exists(_note) ? new SecretRead(SecretState.Lost, null, "a note of an account, but no secret") : Make(false);
            if (read.State != SecretState.Found) _report($"device secret: {read.State}, {read.Why}");
            return read;
        }

        /// <summary>Only after the player was told that the old account cannot be opened here, and chose this.</summary>
        /// <param name="gaveUp">The player also wants it when the phone says "later" once more: it has said so again and again.</param>
        public SecretRead StartAnew(bool gaveUp = false)
        {
            // Asked once more: between the question and the press the old one may have come back.
            var read = Open();
            return read.State == SecretState.Lost || (gaveUp && read.State == SecretState.Later) ? Make(true) : read;
        }

        /// <summary>After a login.</summary>
        public void Remember(Guid player)
        {
            if (KnownPlayer == player) return;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_note)!);
                File.WriteAllText(_note, player.ToString());
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { _report("could not write the note of the account: " + e.GetType().Name); }
        }

        /// <summary>
        /// The account is deleted: the phone forgets whose it was. The secret stays. It opens nothing of the old account any more, and
        /// by it the server knows this phone, so that deleting is no way to another age (server/Game.Server/Privacy/README.md).
        /// </summary>
        /// <returns>False: it is still there.</returns>
        public bool Forget()
        {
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

        /// <summary>It counts only when it can be read back. Otherwise the player would play on an account that is gone tomorrow.</summary>
        private SecretRead Make(bool replace)
        {
            var secret = new byte[SecretBytes];
            using (var random = RandomNumberGenerator.Create()) random.GetBytes(secret);
            var problem = _store.Save(secret, replace);
            if (problem != null) return new SecretRead(SecretState.Later, null, "not saved: " + problem);
            var back = Checked(_store.Read());
            return back.State == SecretState.Found && back.Secret.AsSpan().SequenceEqual(secret)
                ? back
                : new SecretRead(SecretState.Later, null, "saved, but it reads differently: " + back.State);
        }

        private static SecretRead Checked(SecretRead read) =>
            read.State == SecretState.Found && read.Secret?.Length != SecretBytes ? new SecretRead(SecretState.Lost, null, "wrong length") : read;
    }
}
