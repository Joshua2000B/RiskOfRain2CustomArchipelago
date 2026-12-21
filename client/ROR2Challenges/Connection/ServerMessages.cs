using System.Text;
using Archipelago.MultiClient.Net;
using Archipelago.MultiClient.Net.Enums;
using Archipelago.MultiClient.Net.MessageLog.Messages;
using BepInEx.Configuration;
using ROR2Challenges.UI;

namespace ROR2Challenges.Connection
{
    /// <summary>Which of the server's messages the Archipelago log shows.</summary>
    internal enum ServerMessageFilter
    {
        /// <summary>Items you send or receive, hints about them, chat, server notices and goals.</summary>
        Relevant,
        /// <summary>Everything, including other players' items and joins.</summary>
        All,
        None,
    }

    /// <summary>
    /// The server's own messages (M12): items found and sent across the multiworld, hints, chat,
    /// goals and releases, in the server's colors, into the Archipelago log.
    /// </summary>
    internal static class ServerMessages
    {
        private static ConfigEntry<ServerMessageFilter> _filter;

        internal static void BindConfig(ConfigFile config)
        {
            _filter = config.Bind("UI", "ServerMessages", ServerMessageFilter.Relevant,
                "Which of the Archipelago server's messages the log shows: Relevant (items you send or receive, hints " +
                "about them, chat, server notices and goals), All, or None.");
        }

        /// <summary>Messages arrive on a socket thread.</summary>
        internal static void Attach(ArchipelagoSession session)
        {
            session.MessageLog.OnMessageReceived += message =>
            {
                // Your check found someone else's item: a popup with the Archipelago logo.
                if (message is ItemSendLogMessage sent && !(message is HintItemSendLogMessage)
                    && sent.IsSenderTheActivePlayer && !sent.IsReceiverTheActivePlayer)
                {
                    var item = sent.Item;
                    var receiver = sent.Receiver.Alias ?? sent.Receiver.Name;
                    var progression = item.Flags.HasFlag(ItemFlags.Advancement);
                    MainThread.Post(() => ApPopups.ItemSent(item.ItemName, receiver, item.LocationName, progression));
                }
                if (!Shows(message)) return;
                // Your own chat sent from the game: the game's chat already shows it.
                if (message is ChatLogMessage chat && chat.IsActivePlayer && ChatLink.IsEcho(chat.Message)) return;
                var text = Format(message);
                MainThread.Post(() =>
                {
                    Log.Info("Server: " + message);
                    ApLog.Add(text);
                });
            };
        }

        private static bool Shows(LogMessage message)
        {
            var filter = _filter?.Value ?? ServerMessageFilter.Relevant;
            if (filter == ServerMessageFilter.None) return false;
            if (filter == ServerMessageFilter.All) return true;
            switch (message)
            {
                case ItemSendLogMessage item:
                    return item.IsRelatedToActivePlayer;
                case ChatLogMessage _:
                case ServerChatLogMessage _:
                case CommandResultLogMessage _:
                case AdminCommandResultLogMessage _:
                case GoalLogMessage _:
                case ReleaseLogMessage _:
                case CollectLogMessage _:
                case CountdownLogMessage _:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>The message's parts in their server colors, as TextMeshPro rich text.</summary>
        private static string Format(LogMessage message)
        {
            var text = new StringBuilder();
            foreach (var part in message.Parts)
            {
                var escaped = $"<noparse>{part.Text.Replace("</noparse>", "")}</noparse>";
                var color = part.Color;
                if (part.IsBackgroundColor || color.R == 255 && color.G == 255 && color.B == 255) text.Append(escaped);
                else text.Append($"<color=#{color.R:x2}{color.G:x2}{color.B:x2}>{escaped}</color>");
            }
            return text.ToString();
        }
    }
}
