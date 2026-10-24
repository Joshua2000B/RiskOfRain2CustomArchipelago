using RoR2;
using ROR2Challenges.Progress;
using ROR2Challenges.Safety;

namespace ROR2Challenges.Stages
{
    /// <summary>
    /// Difficulty options (M10c, slot data "difficulty"): the lobby's default difficulty, Eclipse 1-8
    /// in normal runs, and a forced difficulty. Difficulties are choices of the "Difficulty" rule;
    /// Eclipse levels are hidden by default (excludeByDefault), and each game mode narrows the choices
    /// in <see cref="Run.OverrideRuleChoices"/>, which is hooked here for normal runs only (not Eclipse
    /// mode, Simulacrum or Prismatic Trials). Eclipse's difficulty modifiers come from the chosen
    /// difficulty itself, so a normal run on Eclipse 3 gets them without Eclipse mode's rules. Only
    /// while the Archipelago profile is active; Karma is never touched.
    /// </summary>
    internal static class DifficultyGate
    {
        private static int? _gameDefaultChoice;

        internal static void Install()
        {
            On.RoR2.Run.OverrideRuleChoices += Run_OverrideRuleChoices;
            ProfileGuard.Activated += _ => ApplyDefault();
            ProfileGuard.Deactivated += _ => RestoreDefault();
            Run.onRunStartGlobal += run =>
            {
                if (ProfileGuard.IsActive) Log.Info($"Run difficulty: {run.selectedDifficulty}.");
            };
        }

        private static ProgressStore Store => ProfileGuard.IsActive ? ProgressStore.For(ProfileGuard.ActiveProfile) : null;

        /// <summary>Stores the seed's difficulty settings (difficulty names: Easy, Normal, Hard, Eclipse1-8).</summary>
        internal static void Configure(string defaultDifficulty, bool eclipse, string forced)
        {
            var store = Store;
            if (store == null) return;
            store.DifficultyDefault = defaultDifficulty;
            store.DifficultyEclipse = eclipse;
            store.DifficultyForced = forced;
            store.Save();
            ApplyDefault();
        }

        private static RuleDef DifficultyRule => RuleCatalog.FindRuleDef("Difficulty");

        /// <summary>The lobby starts on the seed's default (or forced) difficulty.</summary>
        private static void ApplyDefault()
        {
            var store = Store;
            var rule = DifficultyRule;
            var name = store?.DifficultyForced ?? store?.DifficultyDefault;
            var choice = rule != null && name != null ? rule.FindChoice(name) : null;
            if (choice == null) return;
            if (_gameDefaultChoice == null) _gameDefaultChoice = rule.defaultChoiceIndex;
            rule.defaultChoiceIndex = choice.localIndex;
        }

        private static void RestoreDefault()
        {
            var rule = DifficultyRule;
            if (rule != null && _gameDefaultChoice != null) rule.defaultChoiceIndex = _gameDefaultChoice.Value;
            _gameDefaultChoice = null;
        }

        private static void Run_OverrideRuleChoices(On.RoR2.Run.orig_OverrideRuleChoices orig, Run self, RuleChoiceMask mustInclude, RuleChoiceMask mustExclude, ulong runSeed)
        {
            orig(self, mustInclude, mustExclude, runSeed);
            var store = Store;
            var rule = DifficultyRule;
            // Normal runs only: Eclipse mode, Simulacrum and the Prismatic Trials keep their own rules.
            if (store == null || rule == null || self.GetType() != typeof(Run)) return;

            if (store.DifficultyEclipse)
            {
                foreach (var choice in rule.choices)
                {
                    if (choice.difficultyIndex < DifficultyIndex.Eclipse1) continue;
                    mustInclude[choice.globalIndex] = true;
                    mustExclude[choice.globalIndex] = false;
                }
            }

            var forced = store.DifficultyForced != null ? rule.FindChoice(store.DifficultyForced) : null;
            if (forced != null)
            {
                foreach (var choice in rule.choices)
                {
                    mustInclude[choice.globalIndex] = false;
                    mustExclude[choice.globalIndex] = true;
                }
                mustInclude[forced.globalIndex] = true;
                mustExclude[forced.globalIndex] = false;
            }
            if (store.DifficultyEclipse || forced != null)
                Log.Debug($"Lobby difficulty: {(forced != null ? "forced " + forced.localName : "Eclipse levels offered")}.");
        }
    }
}
