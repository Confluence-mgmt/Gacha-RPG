namespace Game.Playtest;

/// <summary>Something that the person in front of the computer can understand and do something about. Its words are shown as they are.</summary>
public sealed class PlainException(string words, Exception? because = null) : Exception(words, because);
