using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using ROR2Challenges.Safety;
using ROR2Challenges.UI;

namespace ROR2Challenges.Connection
{
    /// <summary>
    /// Chat link (M12): what you type in the game's chat also goes to the Archipelago server as your
    /// slot's chat, and a message starting with "!" is an Archipelago command (!hint, !remaining,
    /// !release, ...): it goes to the server only, not to the game's chat, and the server's answer
    /// shows in the Archipelago log (F6). Only on the Archipelago profile while connected.
    /// The server repeats every chat line to everyone; for plain messages you sent from the game that
    /// repeat is left out of the log, since the game's chat already shows them.
    /// </summary>
    internal static class ChatLink
    {
        private static ConfigEntry<bool> _sendChat;

        /// <summary>Plain messages sent, waiting for the server's echo (socket thread reads, main thread writes).</summary>
        private static readonly List<string> Echoes = new List<string>();

        internal static void BindConfig(ConfigFile config)
        {
            _sendChat = config.Bind("Chat", "SendToArchipelago", true,
                "Send what you type in the game's chat to the Archipelago server as well. Messages starting with ! " +
                "(Archipelago commands such as !hint) always go to the server only.");
        }

        internal static void Install()
        {
            On.RoR2.UI.ChatBox.SubmitChat += ChatBox_SubmitChat;
        }

        private static void ChatBox_SubmitChat(On.RoR2.UI.ChatBox.orig_SubmitChat orig, RoR2.UI.ChatBox self)
        {
            try
            {
                // A command goes to the server only. The game's own handling still runs (with an empty
                // field) so the chat box closes or keeps focus as usual.
                if (self.inputField && Handle(self.inputField.text)) self.inputField.text = "";
            }
            catch (Exception e)
            {
                Log.Error($"Chat link failed: {e}");
            }
            orig(self);
        }

        /// <summary>
        /// Sends a chat line on to the server. True if it was an Archipelago command, which the game's
        /// chat must not get. (Also ap_dev_chat.)
        /// </summary>
        internal static bool Handle(string raw)
        {
            var text = raw?.Trim();
            if (string.IsNullOrEmpty(text) || !ProfileGuard.IsActive) return false;
            if (text.StartsWith("!"))
            {
                // The server repeats the command as chat, then answers; both show in the log.
                if (!ApConnection.Say(text)) ApLog.Add("Not connected to Archipelago: commands (starting with !) need a connection.");
                return true;
            }
            if ((_sendChat?.Value ?? true) && ApConnection.IsConnected)
            {
                lock (Echoes)
                {
                    Echoes.Add(text);
                    if (Echoes.Count > 20) Echoes.RemoveAt(0);
                }
                ApConnection.Say(text);
            }
            return false;
        }

        /// <summary>True (and forgets it) if this is the server's echo of a plain message sent from the game.</summary>
        internal static bool IsEcho(string message)
        {
            lock (Echoes)
            {
                var index = Echoes.IndexOf(message?.Trim());
                if (index < 0) return false;
                Echoes.RemoveAt(index);
                return true;
            }
        }
    }
}
