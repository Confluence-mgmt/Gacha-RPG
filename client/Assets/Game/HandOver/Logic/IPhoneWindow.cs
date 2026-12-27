namespace Game.HandOver
{
    public enum WindowSays
    {
        /// <summary>There was none since the app was started.</summary>
        Nothing,

        /// <summary>The player chooses, or the file is on its way to the place.</summary>
        Open,

        /// <summary>The file is where the player wanted it.</summary>
        Kept,

        /// <summary>The player chose no place.</summary>
        Cancelled,

        /// <summary>There is no room for it.</summary>
        NoRoom,

        /// <summary>The phone has no such window, or the place did not take the file.</summary>
        Failed,
    }

    /// <summary>The phone's own window that asks where to put a file, and the folder that only this app can read. A stand-in in the tests.</summary>
    public interface IPhoneWindow
    {
        /// <summary>Private, and in no backup. It holds nothing but the one file.</summary>
        string Folder { get; }

        /// <summary>Asks the player. The file lies in Folder under the name that the player sees.</summary>
        void Open(string file);

        /// <summary>Asked with every picture while it is open.</summary>
        WindowSays Says { get; }

        /// <summary>Away with it. What the player has said yes to already may still be written, and so long Says stays Open.</summary>
        void Close();
    }
}
