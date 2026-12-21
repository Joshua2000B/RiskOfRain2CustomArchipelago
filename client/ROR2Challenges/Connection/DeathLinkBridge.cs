using System;
using System.Linq;
using Archipelago.MultiClient.Net;
using Archipelago.MultiClient.Net.BounceFeatures.DeathLink;
using RoR2;
using ROR2Challenges.Safety;
using UnityEngine.Networking;

namespace ROR2Challenges.Connection
{
    /// <summary>
    /// DeathLink (M12, option "death_link"). A run that ends on a Defeat screen sends a death; a
    /// revive (Dio's Best Friend, ...) means no Defeat screen, so it sends nothing, and neither do the
    /// endings that aren't deaths (N'kuhana's sacrifice, wins). A received death kills you at once,
    /// with a death quote naming who you followed; it can still be revived. A death caused by a
    /// received link never sends one back. Server side; in single player that is us.
    /// </summary>
    internal static class DeathLinkBridge
    {
        private const string QuoteToken = "ROR2CHALLENGES_DEATHLINK";

        // Second person (your game-over screen and chat), third person (other players' chat). {0} is the victim.
        private static readonly (string You, string Them)[] Quotes =
        {
            ("Your death was linked to {1}'s demise.", "{0}'s death was linked to {1}'s demise."),
            ("You followed {1} into the void.", "{0} followed {1} into the void."),
            ("{1} took you down with them.", "{1} took {0} down with them."),
            ("You shared {1}'s fate.", "{0} shared {1}'s fate."),
            ("The planet claimed {1}, and you with them.", "The planet claimed {1}, and {0} with them."),
            ("You felt {1}'s last breath, then your own.", "{0} felt {1}'s last breath, then their own."),
            ("{1} died, and the multiworld demanded company.", "{1} died, and the multiworld demanded {0}'s company."),
            ("{1} is so bad at their game that you died too.", "{1} is so bad at their game that {0} died too."),
            ("That was not {1}'s fault, it was yours.", "That was not {1}'s fault, it was {0}'s."),
            ("{1} hates you, specifically.", "{1} hates {0}, specifically."),
        };

        private static readonly Random Rng = new Random();
        private static DeathLinkService _service;
        private static string _slot;

        private static string _pendingSource; // received during a run; waits for a living body
        private static string _killingFor;    // set while our kill is being processed
        private static bool _diedToLink;      // the last death was a link's; cleared by a revive

        internal static bool Enabled => _service != null;

        internal static void Install()
        {
            On.RoR2.GlobalEventManager.OnPlayerCharacterDeath += GlobalEventManager_OnPlayerCharacterDeath;
            Run.onClientGameOverGlobal += OnGameOver;
            Run.onRunStartGlobal += _ => Reset();
            Run.onRunDestroyGlobal += _ => Reset();
            CharacterBody.onBodyStartGlobal += body =>
            {
                if (body && body == LocalBody) _diedToLink = false; // a new stage, or a revive
            };
            RoR2Application.onUpdate += Update;
        }

        private static void Reset()
        {
            _pendingSource = null;
            _killingFor = null;
            _diedToLink = false;
        }

        /// <summary>On connect, from the slot data. Received links arrive on a socket thread.</summary>
        internal static void Attach(ArchipelagoSession session, string slot, bool enabled)
        {
            Detach();
            if (!enabled) return;
            _slot = slot;
            _service = session.CreateDeathLinkService();
            _service.OnDeathLinkReceived += link => MainThread.Post(() => Receive(link.Source, link.Cause));
            _service.EnableDeathLink();
            Log.Info("DeathLink enabled.");
        }

        internal static void Detach()
        {
            _service = null;
            _pendingSource = null;
        }

        private static CharacterBody LocalBody => LocalUserManager.GetFirstLocalUser()?.cachedBody;

        /// <summary>A death from another player (or ap_dev_deathlink).</summary>
        internal static void Receive(string source, string cause)
        {
            if (!ProfileGuard.IsActive) return;
            Notify.Chat($"<color=#ff7c7c>DeathLink</color> from {source}{(string.IsNullOrEmpty(cause) ? "" : $": {cause}")}");
            if (!Run.instance || Run.instance.isGameOverServer)
            {
                Log.Info("DeathLink received outside a run; ignored.");
                return;
            }
            _pendingSource = source;
            Update();
        }

        private static void Update()
        {
            if (_pendingSource == null || !Run.instance || !NetworkServer.active) return;
            var body = LocalBody;
            if (!body || !body.healthComponent || !body.healthComponent.alive) return; // between stages: wait for the body
            var source = _pendingSource;
            _pendingSource = null;
            _killingFor = source;
            try
            {
                body.healthComponent.Suicide();
            }
            finally
            {
                _killingFor = null;
            }
            _diedToLink = !body.healthComponent.alive;
        }

        private static void GlobalEventManager_OnPlayerCharacterDeath(On.RoR2.GlobalEventManager.orig_OnPlayerCharacterDeath orig,
            GlobalEventManager self, DamageReport damageReport, NetworkUser victimNetworkUser)
        {
            var local = LocalUserManager.GetFirstLocalUser()?.currentNetworkUser;
            if (_killingFor == null || !victimNetworkUser || victimNetworkUser != local)
            {
                orig(self, damageReport, victimNetworkUser);
                return;
            }
            // Our own death quote: on the game-over screen (second person) and in chat.
            var source = _killingFor.Replace("{", "(").Replace("}", ")");
            var quote = Quotes[Rng.Next(Quotes.Length)];
            foreach (var language in new[] { Language.currentLanguage, Language.english }.Where(l => l != null).Distinct())
            {
                language.SetStringByToken(QuoteToken, quote.Them.Replace("{1}", source));
                language.SetStringByToken(QuoteToken + "_2P", quote.You.Replace("{1}", source));
            }
            if (victimNetworkUser.masterController) victimNetworkUser.masterController.finalMessageTokenServer = QuoteToken;
            Chat.SendBroadcastChat(new Chat.PlayerDeathChatMessage { subjectAsNetworkUser = victimNetworkUser, baseToken = QuoteToken });
        }

        private static void OnGameOver(Run run, RunReport report)
        {
            var ending = report?.gameEnding;
            if (!Enabled || !ProfileGuard.IsActive || !ending || ending.isWin || ending.cachedName == "CRSacrificeEndingBad") return;
            if (_diedToLink)
            {
                Log.Info("Run lost to a received DeathLink; not sending one back.");
                return;
            }
            var cause = Cause(report, ending);
            try
            {
                _service.SendDeathLink(new DeathLink(_slot, cause));
                Notify.Chat($"<color=#ff7c7c>DeathLink</color> sent: {cause}");
            }
            catch (Exception e)
            {
                Notify.Chat("Could not send the DeathLink; see the log.");
                Log.Error(e);
            }
        }

        /// <summary>
        /// The game's own death quote, as the other players read it ("Slot should select a different
        /// character." for your "Choose a new character?"), in English. Without one: "Slot was killed by a
        /// Stone Golem on Distant Roost."
        /// </summary>
        private static string Cause(RunReport report, GameEndingDef ending)
        {
            var scene = SceneCatalog.mostRecentSceneDef;
            var where = scene ? $" on {Language.GetString(scene.nameToken)}" : "";
            if (ending.cachedName == "EscapeSequenceFailed") return $"{_slot} didn't escape the moon in time.";
            RunReport.PlayerInfo player = null;
            for (var i = 0; i < report.playerInfoCount; i++)
            {
                var info = report.GetPlayerInfo(i);
                if (info != null && info.isLocalPlayer)
                {
                    player = info;
                    break;
                }
            }
            var quote = DeathQuote(player?.finalMessageToken);
            if (quote != null) return quote;
            var killer = player != null && player.killerBodyIndex != BodyIndex.None ? BodyCatalog.GetBodyPrefabBodyComponent(player.killerBodyIndex) : null;
            var killerName = killer ? Language.GetString(killer.baseNameToken) : null;
            return string.IsNullOrEmpty(killerName) ? $"{_slot} died{where}." : $"{_slot} was killed by {killerName}{where}.";
        }

        /// <summary>
        /// A death quote token's third-person text ("{0} should select a different character.") with
        /// the slot name; the game shows you its "_2P" twin. Null if there's no such text.
        /// </summary>
        private static string DeathQuote(string token)
        {
            if (string.IsNullOrEmpty(token) || token == QuoteToken) return null;
            try
            {
                var language = Language.english ?? Language.currentLanguage;
                var text = language?.GetLocalizedStringByToken(token);
                if (string.IsNullOrEmpty(text) || text == token) return null;
                var quote = string.Format(text, _slot).Trim();
                // The protocol asks for the player's name in the cause.
                return quote.Contains(_slot) ? quote : $"{_slot}: {quote}";
            }
            catch (FormatException)
            {
                return null;
            }
        }
    }
}
