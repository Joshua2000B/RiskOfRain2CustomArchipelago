using BepInEx.Configuration;
using ROR2Challenges.UI;

namespace ROR2Challenges
{
    /// <summary>The mod's messages: into the Archipelago log, and the game's chat if configured. Local only.</summary>
    internal static class Notify
    {
        private const string Prefix = "<color=#c47cff>[AP]</color> ";
        private static ConfigEntry<bool> _alsoInChat;

        internal static void BindConfig(ConfigFile config)
        {
            _alsoInChat = config.Bind("UI", "AlsoInChat", false,
                "Also show the mod's messages in the game's chat box (the Archipelago log always has them).");
        }

        internal static void Chat(string message)
        {
            Log.Info(message);
            ApLog.Add(message);
            if (_alsoInChat?.Value ?? false) RoR2.Chat.AddMessage(Prefix + message);
        }
    }
}
