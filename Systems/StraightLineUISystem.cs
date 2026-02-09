using cohtml.Net;
using Colossal.UI.Binding;
using Game;
using Game.SceneFlow;
using Game.Tools;
using Game.UI;
using Unity.Entities;

namespace StraightLandscaper.Systems
{
    /// <summary>
    /// Injects a toggle button and status panel into the game UI when the terrain tool is active.
    /// Uses cohtml View.ExecuteScript for DOM injection, plus TriggerBinding for button callback.
    ///
    /// v3.1: Updated status messages for Ctrl+Click flow.
    /// </summary>
    public partial class StraightLineUISystem : UISystemBase
    {
        private View _uiView;
        private ToolSystem _toolSystem;
        private bool _isVisible;
        private string _lastStatus = "";
        private bool _lastToggleState;

        private const string PanelId = "straight-landscaper-panel";

        protected override void OnCreate()
        {
            base.OnCreate();
            _toolSystem = World.GetOrCreateSystemManaged<ToolSystem>();

            try
            {
                _uiView = GameManager.instance.userInterface.view.View;
                Mod.log.Info("StraightLineUISystem: View acquired");
            }
            catch (System.Exception e)
            {
                Mod.log.Warn($"StraightLineUISystem: Could not get View: {e.Message}");
            }

            // Register TriggerBinding so the UI button can call back to toggle mode
            try
            {
                AddBinding(new TriggerBinding(
                    "straightLandscaper",
                    "toggleStraightLine",
                    () =>
                    {
                        var lineSystem = StraightLineSystem.Instance;
                        if (lineSystem != null)
                        {
                            lineSystem.ToggleMode();
                            Mod.log.Info("Toggle triggered from UI button");
                        }
                    }));

                AddUpdateBinding(new GetterValueBinding<bool>(
                    "straightLandscaper",
                    "isStraightLineActive",
                    () => StraightLineSystem.Instance?.IsToggleActive ?? false));

                Mod.log.Info("StraightLineUISystem: Bindings registered");
            }
            catch (System.Exception e)
            {
                Mod.log.Warn($"StraightLineUISystem: Could not register bindings: {e.Message}");
            }
        }

        protected override void OnUpdate()
        {
            if (_uiView == null) return;

            bool shouldShow = _toolSystem?.activeTool is TerrainToolSystem;

            if (shouldShow && !_isVisible)
            {
                InjectUI();
                _isVisible = true;
            }
            else if (!shouldShow && _isVisible)
            {
                RemoveUI();
                _isVisible = false;
                _lastStatus = "";
                _lastToggleState = false;
            }

            if (_isVisible)
            {
                UpdateStatus();
            }
        }

        protected override void OnDestroy()
        {
            if (_isVisible && _uiView != null)
            {
                RemoveUI();
            }
            base.OnDestroy();
        }

        private void InjectUI()
        {
            string css = @"
                #" + PanelId + @" {
                    position: fixed;
                    bottom: 260rem;
                    right: 10rem;
                    background: rgba(24, 30, 40, 0.92);
                    border: 1rem solid rgba(128, 200, 255, 0.35);
                    border-radius: 8rem;
                    padding: 10rem 14rem;
                    color: #d0e8ff;
                    font-family: 'Inter', sans-serif;
                    font-size: 12rem;
                    z-index: 9999;
                    min-width: 220rem;
                    pointer-events: auto;
                    box-shadow: 0 4rem 16rem rgba(0, 0, 0, 0.5);
                }
                #" + PanelId + @" .sl-header {
                    display: flex;
                    align-items: center;
                    justify-content: space-between;
                    margin-bottom: 6rem;
                }
                #" + PanelId + @" .sl-title {
                    font-size: 13rem;
                    font-weight: 600;
                    color: #80ccff;
                    letter-spacing: 0.5rem;
                }
                #" + PanelId + @" .sl-toggle-btn {
                    background: rgba(80, 80, 80, 0.8);
                    border: 1rem solid rgba(128, 200, 255, 0.3);
                    border-radius: 4rem;
                    color: #a0c0dd;
                    padding: 4rem 12rem;
                    cursor: pointer;
                    font-size: 12rem;
                    font-weight: 600;
                    min-width: 40rem;
                    text-align: center;
                }
                #" + PanelId + @" .sl-toggle-btn:hover {
                    background: rgba(100, 100, 100, 0.9);
                }
                #" + PanelId + @" .sl-toggle-btn.active {
                    background: rgba(0, 120, 200, 0.8);
                    color: #ffffff;
                    border-color: rgba(128, 200, 255, 0.7);
                }
                #" + PanelId + @" .sl-toggle-btn.active:hover {
                    background: rgba(0, 140, 230, 0.9);
                }
                #" + PanelId + @" .sl-status {
                    color: #80e0a0;
                    font-weight: 500;
                    margin-top: 4rem;
                }
            ";

            string html = @"
                <div id=""" + PanelId + @""">
                    <div class=""sl-header"">
                        <span class=""sl-title"">Straight Landscaper</span>
                        <button id=""" + PanelId + @"-toggle"" class=""sl-toggle-btn""
                                onclick=""engine.trigger('straightLandscaper.toggleStraightLine')"">
                            OFF
                        </button>
                    </div>
                    <div class=""sl-status"" id=""" + PanelId + @"-status"">Press L or click toggle to enable</div>
                </div>
            ";

            // Inject CSS
            string cssScript = "{ let s = document.createElement('style'); s.id = '"
                + PanelId + "-css'; s.textContent = `" + EscapeForJS(css) + "`; document.head.appendChild(s); }";
            _uiView.ExecuteScript(cssScript);

            // Inject HTML
            string htmlScript = "{ let d = document.createElement('div'); d.innerHTML = `"
                + EscapeForJS(html) + "`; document.body.appendChild(d.firstElementChild); }";
            _uiView.ExecuteScript(htmlScript);

            Mod.log.Info("StraightLineUISystem: Panel injected with toggle button");
        }

        private void RemoveUI()
        {
            string script = "{"
                + " let p = document.getElementById('" + PanelId + "'); if (p) p.remove();"
                + " let s = document.getElementById('" + PanelId + "-css'); if (s) s.remove();"
                + "}";
            _uiView.ExecuteScript(script);
        }

        private void UpdateStatus()
        {
            var lineSystem = StraightLineSystem.Instance;
            bool isActive = lineSystem?.IsToggleActive ?? false;
            string status;

            if (lineSystem == null || !isActive)
            {
                status = "Press L or click toggle to enable";
            }
            else
            {
                switch (lineSystem.State)
                {
                    case StraightLineSystem.LineState.WaitingForStart:
                        status = "Ctrl+Click to set anchor (A)";
                        break;
                    case StraightLineSystem.LineState.Guiding:
                        status = "Ctrl+Click to lock direction (B)";
                        break;
                    case StraightLineSystem.LineState.Locked:
                        status = "Direction locked \u2014 drag to paint | Right-click to re-aim";
                        break;
                    default:
                        status = "Press L or click toggle to enable";
                        break;
                }
            }

            // Update status text
            if (status != _lastStatus)
            {
                _lastStatus = status;
                string script = "{ let el = document.getElementById('" + PanelId + "-status');"
                    + " if (el) el.textContent = '" + EscapeForJS(status) + "'; }";
                _uiView.ExecuteScript(script);
            }

            // Update toggle button visual state
            if (isActive != _lastToggleState)
            {
                _lastToggleState = isActive;
                string btnText = isActive ? "ON" : "OFF";
                string btnClass = isActive ? "sl-toggle-btn active" : "sl-toggle-btn";
                string btnScript = "{ let b = document.getElementById('" + PanelId + "-toggle');"
                    + " if (b) { b.textContent = '" + btnText + "'; b.className = '" + btnClass + "'; } }";
                _uiView.ExecuteScript(btnScript);
            }
        }

        private static string EscapeForJS(string input)
        {
            return input
                .Replace("\\", "\\\\")
                .Replace("'", "\\'")
                .Replace("`", "\\`")
                .Replace("\r", "")
                .Replace("\n", " ");
        }
    }
}
