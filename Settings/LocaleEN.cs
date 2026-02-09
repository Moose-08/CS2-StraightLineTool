using Colossal;
using System.Collections.Generic;

namespace StraightLandscaper.Settings
{
    public class LocaleEN : IDictionarySource
    {
        private readonly ModSettings _settings;

        public LocaleEN(ModSettings settings)
        {
            _settings = settings;
        }

        public IEnumerable<KeyValuePair<string, string>> ReadEntries(
            IList<IDictionaryEntryError> errors,
            Dictionary<string, int> indexCounts)
        {
            return new Dictionary<string, string>
            {
                // Settings page title
                { _settings.GetSettingsLocaleID(), "Straight Landscaper" },

                // Binding map name
                { _settings.GetBindingMapLocaleID(), "Straight Landscaper" },

                // Tab
                { _settings.GetOptionTabLocaleID(ModSettings.kTab), "Settings" },

                // Groups
                { _settings.GetOptionGroupLocaleID(ModSettings.kKeybindingsGroup), "Keybindings" },
                { _settings.GetOptionGroupLocaleID(ModSettings.kAppearanceGroup), "Guide Line Appearance" },

                // Toggle key binding
                { _settings.GetOptionLabelLocaleID(nameof(ModSettings.ModifierKey)), "Toggle Straight Line" },
                { _settings.GetOptionDescLocaleID(nameof(ModSettings.ModifierKey)),
                    "Press to toggle straight line mode on/off. When active, Ctrl+Click to set anchor (A), Ctrl+Click again to lock direction (B)." },
                { _settings.GetBindingKeyLocaleID(ModSettings.kModifierAction), "Toggle Straight Line" },

                // Show Guide Line
                { _settings.GetOptionLabelLocaleID(nameof(ModSettings.ShowGuideLine)), "Show Guide Line" },
                { _settings.GetOptionDescLocaleID(nameof(ModSettings.ShowGuideLine)),
                    "Show or hide the guide line overlay when drawing straight lines." },
            };
        }

        public void Unload()
        {
        }
    }
}
