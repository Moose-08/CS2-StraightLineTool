using Colossal.IO.AssetDatabase;
using Colossal.Logging;
using Game;
using Game.Modding;
using Game.SceneFlow;
using Game.Tools;
using StraightLandscaper.Patches;
using StraightLandscaper.Settings;
using StraightLandscaper.Systems;

namespace StraightLandscaper
{
    public class Mod : IMod
    {
        public static ILog log = LogManager.GetLogger($"{nameof(StraightLandscaper)}.{nameof(Mod)}")
            .SetShowsErrorsInUI(false);

        private ModSettings _settings;
        private Patcher _patcher;

        public void OnLoad(UpdateSystem updateSystem)
        {
            log.Info(nameof(OnLoad));

            if (GameManager.instance.modManager.TryGetExecutableAsset(this, out var asset))
                log.Info($"Current mod asset at {asset.path}");

            // 1. Create settings
            _settings = new ModSettings(this);

            // 2. Register key bindings FIRST (must be before RegisterInOptionsUI)
            _settings.RegisterKeyBindings();
            log.Info("Key bindings registered");

            // 3. Register in options UI
            _settings.RegisterInOptionsUI();
            log.Info("Settings registered in options UI");

            // 4. Add localization
            GameManager.instance.localizationManager.AddSource("en-US", new LocaleEN(_settings));
            log.Info("Localization source added");

            // 5. Load saved settings
            AssetDatabase.global.LoadSettings("StraightLandscaper", _settings, new ModSettings(this));
            log.Info("Settings loaded");

            // Apply Harmony patches
            _patcher = new Patcher("StraightLandscaper", log);
            if (!_patcher.PatchesApplied)
            {
                log.Warn("Harmony patches could not be applied. " +
                         "The mod will still load but brush application along lines may not work.");
            }

            // Register systems — StraightLineSystem MUST run before TerrainToolSystem
            // so our state (HasApplyPosition, ConstrainedPosition, etc.) is fresh
            // when the Harmony patches read it during TerrainToolSystem.OnUpdate.
            updateSystem.UpdateBefore<StraightLineSystem, TerrainToolSystem>(SystemUpdatePhase.ToolUpdate);
            log.Info("StraightLineSystem registered BEFORE TerrainToolSystem at ToolUpdate phase");

            updateSystem.UpdateAt<StraightLineUISystem>(SystemUpdatePhase.UIUpdate);
            log.Info("StraightLineUISystem registered at UIUpdate phase");

            updateSystem.UpdateAt<GuideLineOverlaySystem>(SystemUpdatePhase.Rendering);
            log.Info("GuideLineOverlaySystem registered at Rendering phase");

            log.Info("StraightLandscaper loaded successfully");
        }

        public void OnDispose()
        {
            log.Info(nameof(OnDispose));

            if (_settings != null)
            {
                _settings.UnregisterInOptionsUI();
                _settings = null;
            }

            _patcher?.UnPatchAll();
            log.Info("Harmony patches removed");
        }
    }
}
