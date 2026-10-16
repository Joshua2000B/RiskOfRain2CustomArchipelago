using RoR2;

namespace ROR2Challenges
{
    /// <summary>Local, client-side chat lines (not sent to other players).</summary>
    internal static class Notify
    {
        private const string Prefix = "<color=#c47cff>[AP]</color> ";

        internal static void Chat(string message)
        {
            Log.Info(message);
            RoR2.Chat.AddMessage(Prefix + message);
        }
    }
}
