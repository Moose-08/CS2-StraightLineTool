using Colossal.Logging;
using Game.Tools;
using HarmonyLib;
using StraightLandscaper.Systems;
using Unity.Mathematics;

namespace StraightLandscaper.Patches
{
    /// <summary>
    /// v3.0 Harmony patch — cursor constraint via GetRaycastResult override.
    ///
    /// This is the ONLY patch needed. When the direction is locked, it overrides
    /// the ControlPoint position returned by GetRaycastResult to project the cursor
    /// onto the locked line. The game's native terrain painting (click-and-drag)
    /// works normally but the brush follows the straight line.
    ///
    /// No ApplyPatch, no CancelPatch — the game handles everything natively.
    /// We just feed it slightly modified raycast results.
    /// </summary>
    [HarmonyPatch(typeof(ToolBaseSystem), "GetRaycastResult",
        new[] { typeof(ControlPoint) },
        new[] { ArgumentType.Out })]
    public static class RaycastResultPatch
    {
        private static ILog _log = Mod.log;
        private static bool _logged;

        /// <summary>
        /// After GetRaycastResult returns, override the ControlPoint position
        /// when direction is locked. Projects the actual terrain hit onto the
        /// locked line direction so the brush follows the straight line.
        /// </summary>
        [HarmonyPostfix]
        public static void Postfix(ToolBaseSystem __instance, ref ControlPoint controlPoint, ref bool __result)
        {
            if (!(__instance is TerrainToolSystem))
                return;

            var lineSystem = StraightLineSystem.Instance;
            if (lineSystem == null || !lineSystem.IsLocked)
                return;

            // Override position to constrained point on the line
            float3 constrained = lineSystem.ConstrainedPosition;
            controlPoint.m_Position = constrained;
            controlPoint.m_HitPosition = constrained;
            __result = true;

            if (!_logged)
            {
                _log.Info("RaycastResultPatch: Constraining cursor to locked line direction");
                _logged = true;
            }
        }
    }
}
