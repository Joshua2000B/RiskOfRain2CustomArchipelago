using RoR2;
using ROR2Challenges.Progress;
using ROR2Challenges.Safety;
using UnityEngine;

namespace ROR2Challenges.Connection
{
    internal static class ConnectionCommands
    {
        [ConCommand(commandName = "ap_connect", flags = ConVarFlags.None,
            helpText = "Archipelago Challenges: connect to a server. ap_connect <host:port> <slot name> [password]")]
        private static void CCConnect(ConCommandArgs args)
        {
            if (args.Count < 2)
            {
                Debug.Log("[AP] Usage: ap_connect <host:port> <slot name> [password]  (quote names with spaces)");
                return;
            }
            ApConnection.Connect(args.GetArgString(0), args.GetArgString(1), args.Count > 2 ? args.GetArgString(2) : null);
        }

        [ConCommand(commandName = "ap_reconnect", flags = ConVarFlags.None,
            helpText = "Archipelago Challenges: reconnect to the last server with the bound slot. ap_reconnect [password]")]
        private static void CCReconnect(ConCommandArgs args)
        {
            var profile = ProfileGuard.ActiveProfile;
            var store = profile != null ? ProgressStore.For(profile) : null;
            if (store?.LastServer == null || store.BoundSlot == null)
            {
                Debug.Log("[AP] Nothing to reconnect to yet; use ap_connect.");
                return;
            }
            ApConnection.Connect(store.LastServer, store.BoundSlot, args.Count > 0 ? args.GetArgString(0) : null);
        }

        [ConCommand(commandName = "ap_disconnect", flags = ConVarFlags.None,
            helpText = "Archipelago Challenges: disconnect from the server.")]
        private static void CCDisconnect(ConCommandArgs args) => ApConnection.Disconnect("disconnected by you");
    }
}
