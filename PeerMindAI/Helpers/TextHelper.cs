namespace PeerMindAI.Helpers;

/// <summary>Small text functions shared by the services.</summary>
public static class TextHelper
{
    /// <summary>Cuts <paramref name="text"/> to at most <paramref name="maxLength"/> characters, ending with "…" when it was cut.</summary>
    public static string Shorten(string text, int maxLength) =>
        text.Length <= maxLength ? text : text[..(maxLength - 1)].TrimEnd() + "…";
}
