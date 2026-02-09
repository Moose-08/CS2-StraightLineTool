using Colossal.IO.AssetDatabase;
using Game.Input;
using Game.Modding;
using Game.Settings;
using UnityEngine;

namespace StraightLandscaper.Settings
{
    [FileLocation("StraightLandscaper")]
    [SettingsUIKeyboardAction(kModifierAction, ActionType.Button)]
    public class ModSettings : ModSetting
    {
        public static ModSettings Instance { get; private set; }

        public const string kModifierAction = "StraightLineModifier";
        public const string kTab = "main";
        public const string kKeybindingsGroup = "Keybindings";
        public const string kAppearanceGroup = "GuidelineAppearance";

        public ModSettings(IMod mod) : base(mod)
        {
            Instance = this;
        }

        // ── Keybindings ──

        [SettingsUISection(kTab, kKeybindingsGroup)]
        [SettingsUIKeyboardBinding(BindingKeyboard.L, kModifierAction)]
        public ProxyBinding ModifierKey { get; set; }

        // ── Appearance ──

        [SettingsUISection(kTab, kAppearanceGroup)]
        public bool ShowGuideLine { get; set; } = true;

        public Color GuidelineColor => new Color(0f, 0.8f, 1f, 1f);

        public override void SetDefaults()
        {
            ShowGuideLine = true;
        }
    }
}
