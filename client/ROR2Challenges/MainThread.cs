using System;
using System.Collections.Concurrent;

namespace ROR2Challenges
{
    /// <summary>
    /// Archipelago callbacks arrive on socket threads; Unity and the game must only be touched from the
    /// main thread. Work is queued here and drained from the plugin's Update.
    /// </summary>
    internal static class MainThread
    {
        private static readonly ConcurrentQueue<Action> Queue = new ConcurrentQueue<Action>();

        internal static void Post(Action action) => Queue.Enqueue(action);

        internal static void Drain()
        {
            while (Queue.TryDequeue(out var action))
            {
                try
                {
                    action();
                }
                catch (Exception e)
                {
                    Log.Error($"Main-thread task failed: {e}");
                }
            }
        }
    }
}
