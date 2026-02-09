using Colossal.Logging;
using HarmonyLib;
using System;

namespace StraightLandscaper.Patches
{
    public class Patcher
    {
        private readonly string _harmonyId;
        private readonly Harmony _harmony;

        public bool PatchesApplied { get; private set; }

        public Patcher(string harmonyId, ILog log)
        {
            _harmonyId = harmonyId;
            _harmony = new Harmony(harmonyId);

            try
            {
                _harmony.PatchAll(typeof(Patcher).Assembly);
                PatchesApplied = true;
                log.Info("Harmony patches applied successfully");
            }
            catch (Exception e)
            {
                log.Error(e, "Failed to apply Harmony patches");
                UnPatchAll();
            }
        }

        public void UnPatchAll()
        {
            _harmony?.UnpatchAll(_harmonyId);
            PatchesApplied = false;
        }
    }
}
