using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace Game.Playtest;

/// <summary>
/// Where the game world of this computer lies. Not in the folder of the zip: a newer zip goes on with the same world. In the folder of this user of Windows, which other users cannot read.
/// </summary>
public sealed class Home
{
    /// <summary>For tests: another place.</summary>
    public const string Variable = "PLAYTEST_HOME";

    private Home(string folder) => Folder = folder;

    public string Folder { get; }

    /// <summary>The files of Postgres.</summary>
    public string World => Path.Combine(Folder, "world");

    /// <summary>The password between our server and its Postgres. Made here, and it never leaves this computer.</summary>
    public string KeyFile => Path.Combine(Folder, "database-key.txt");

    public string Log => Path.Combine(Folder, "server.log");
    public string DatabaseLog => Path.Combine(Folder, "database.log");
    private string LockFile => Path.Combine(Folder, "running.lock");

    /// <summary>The door for the other three files: Door.</summary>
    public string DoorName => "game-playtest-" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Folder)))[..16];

    public static Home Find()
    {
        var folder = Environment.GetEnvironmentVariable(Variable);
        if (string.IsNullOrWhiteSpace(folder)) folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.Create), "GamePlaytest");
        return At(folder);
    }

    public static Home At(string folder)
    {
        folder = Path.GetFullPath(folder);
        if (OperatingSystem.IsWindows()) Directory.CreateDirectory(folder);
        else Directory.CreateDirectory(folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        return new(folder);
    }

    /// <summary>Whoever holds it is the one server on this world. The system lets go of it when the program ends, however it ends.</summary>
    /// <returns>Null: another one runs.</returns>
    public FileStream? TryLock()
    {
        try { return new(LockFile, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
        catch (IOException) { return null; }
    }

    /// <summary>The same password at every start. Nobody ever sees or types it.</summary>
    public string Key()
    {
        if (File.Exists(KeyFile) && File.ReadAllText(KeyFile).Trim() is { Length: 64 } known) return known;
        // Without it an old world would never open again. That cannot come from a computer that was switched off: the file is there before the world.
        if (Directory.Exists(World)) throw new PlainException($"The file {KeyFile} is gone, and without it the saved game cannot be opened. Double click \"Start over\" to begin a new one.");
        var key = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var fresh = KeyFile + ".new";
        var options = new FileStreamOptions { Mode = FileMode.Create, Access = FileAccess.Write };
        if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        using (var file = new FileStream(fresh, options))
        {
            file.Write(Encoding.ASCII.GetBytes(key));
            file.Flush(flushToDisk: true);
        }
        File.Move(fresh, KeyFile, overwrite: true);
        return key;
    }

    /// <summary>The world of now gets the time as its name. It is not deleted: README.md says how to get rid of old ones.</summary>
    public void PutAside()
    {
        if (!Directory.Exists(World)) return;
        var name = $"{World}-until-{DateTime.UtcNow.ToString("yyyy-MM-dd-HHmmss", System.Globalization.CultureInfo.InvariantCulture)}";
        // A virus scanner may still look at a file of it.
        for (var tries = 1; ; tries++)
            try
            {
                Directory.Move(World, name);
                return;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                if (tries == 20) throw new PlainException("Windows still holds the files of the old game. Restart the computer and try again.", e);
                Thread.Sleep(500);
            }
    }

    /// <summary>
    /// The programs of Postgres take a path in the old letters of Windows only, so "Ж" or "é" in it can stop them. Windows has a second, short name of plain letters for most folders.
    /// </summary>
    /// <exception cref="PlainException">There is none, and the path has letters that would get lost.</exception>
    public static string ForPostgres(string path)
    {
        if (!OperatingSystem.IsWindows() || Ascii(path)) return path;
        var letters = new char[1024];
        var length = GetShortPathName(path, letters, letters.Length);
        var found = length > 0 && length < letters.Length ? new string(letters, 0, (int)length) : path;
        return Ascii(found) || SurvivesOldLetters(found) ? found
            : throw new PlainException($"The database cannot work in the folder {path}, because of the letters in its name. Move the whole folder of the game to C:\\Game and double click Start there.");
    }

    private static bool Ascii(string text) => text.All(char.IsAscii);

    private static bool SurvivesOldLetters(string text)
    {
        var old = CodePagesEncodingProvider.Instance.GetEncoding(0);
        return old != null && old.GetString(old.GetBytes(text)) == text;
    }

    [DllImport("kernel32.dll", EntryPoint = "GetShortPathNameW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern uint GetShortPathName(string path, [Out] char[] shortPath, int length);
}
