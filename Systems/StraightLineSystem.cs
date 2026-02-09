using System.Collections.Generic;
using System.Reflection;
using Colossal.Logging;
using Game;
using Game.Input;
using Game.Tools;
using StraightLandscaper.Settings;
using StraightLandscaper.Utility;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.InputSystem;

namespace StraightLandscaper.Systems
{
    /// <summary>
    /// Core system for straight-line landscaping with cursor constraint.
    ///
    /// v3.1 architecture: Ctrl+Click to set anchor (A), Ctrl+Click again to lock
    /// direction (B). Once locked, cursor is constrained to the A→B direction via
    /// a GetRaycastResult postfix patch. Normal left-click/drag paints terrain
    /// along the locked line using the game's native brush pipeline.
    ///
    /// Right-click unlocks direction (keeps anchor A for re-aiming).
    /// Ctrl+Click while locked resets and sets a new anchor.
    ///
    /// Direction is computed from XZ components only (Y/height ignored) so terrain
    /// slope differences don't affect the lock direction.
    /// </summary>
    public partial class StraightLineSystem : GameSystemBase
    {
        public enum LineState
        {
            /// <summary>Toggle OFF — system is passive, tool works normally.</summary>
            Disabled,
            /// <summary>Toggle ON, waiting for Ctrl+Click to set anchor (A).</summary>
            WaitingForStart,
            /// <summary>Anchor set, guide line follows cursor, waiting for Ctrl+Click to lock (B).</summary>
            Guiding,
            /// <summary>Direction locked A→B, cursor constrained to line.</summary>
            Locked,
        }

        public static StraightLineSystem Instance { get; private set; }

        private ILog _log;
        private ToolSystem _toolSystem;
        private ToolRaycastSystem _toolRaycastSystem;

        private ProxyAction _modifierAction;
        private bool _modifierActionResolved;

        // State
        private bool _toggleActive;
        private LineState _state = LineState.Disabled;
        private float3 _anchorPosition;       // Point A (world position)
        private bool _hasAnchor;
        private float3 _constrainedPosition;  // Cursor projected onto locked line
        private float3 _lineDirection;         // Normalized XZ direction from A → B

        /// <summary>The locked direction vector (XZ-flat, normalized). Used by overlay renderer.</summary>
        public float3 LineDirection => _lineDirection;
        private bool _wasToolActive;

        private const float MinAnchorDistance = 2f;
        private const float DefaultBrushSpacing = 8f;

        // ── Public state for Harmony patch ──

        /// <summary>True when direction is locked and cursor should be constrained.</summary>
        public bool IsLocked => _state == LineState.Locked;

        /// <summary>Cursor position projected onto the locked line (updated every frame in Locked).</summary>
        public float3 ConstrainedPosition => _constrainedPosition;

        // ── Public state for guide line renderer and UI ──

        public LineState State => _state;
        public bool IsToggleActive => _toggleActive;
        public bool HasAnchor => _hasAnchor;
        public float3 StartPosition => _anchorPosition;
        public List<float3> PreviewPoints { get; private set; } = new List<float3>();
        public float CurrentBrushSpacing => GetBrushSpacing();

        protected override void OnCreate()
        {
            base.OnCreate();
            Instance = this;
            _log = Mod.log;

            _toolSystem = World.GetOrCreateSystemManaged<ToolSystem>();
            _toolRaycastSystem = World.GetOrCreateSystemManaged<ToolRaycastSystem>();

            _log.Info("StraightLineSystem created (v3.2 — native overlay rendering)");
        }

        protected override void OnUpdate()
        {
            bool isActive = IsLandscapingToolActive();

            if (!isActive)
            {
                if (_toggleActive || _state != LineState.Disabled)
                {
                    ResetState();
                }
                _wasToolActive = false;
                return;
            }

            if (!_wasToolActive)
            {
                _modifierActionResolved = false;
                _wasToolActive = true;
            }

            ResolveModifierAction();

            // Check for toggle keybind press (L key)
            if (WasToggleJustPressed())
            {
                ToggleMode();
            }

            if (!_toggleActive)
                return;

            // Ctrl+Click for anchor/direction setting
            bool ctrlHeld = Keyboard.current != null &&
                (Keyboard.current.leftCtrlKey.isPressed || Keyboard.current.rightCtrlKey.isPressed);
            bool leftPressed = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
            bool ctrlClicked = ctrlHeld && leftPressed;
            bool rightClicked = Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame;

            switch (_state)
            {
                case LineState.WaitingForStart:
                    HandleWaitingForStart(ctrlClicked);
                    break;
                case LineState.Guiding:
                    HandleGuidingState(ctrlClicked, rightClicked);
                    break;
                case LineState.Locked:
                    HandleLockedState(ctrlClicked, rightClicked);
                    break;
            }
        }

        // ── State Handlers ──

        /// <summary>WaitingForStart: Ctrl+Click to set anchor (A).</summary>
        private void HandleWaitingForStart(bool ctrlClicked)
        {
            if (ctrlClicked)
            {
                if (TryGetTerrainPosition(out float3 pos))
                {
                    _anchorPosition = pos;
                    _hasAnchor = true;
                    _state = LineState.Guiding;
                    PreviewPoints.Clear();
                    _log.Info($"Anchor (A) set at {_anchorPosition}");
                }
            }
        }

        /// <summary>
        /// Guiding: anchor set, guide line follows cursor freely.
        /// Ctrl+Click to lock direction (B). Right-click to cancel.
        /// </summary>
        private void HandleGuidingState(bool ctrlClicked, bool rightClicked)
        {
            if (rightClicked)
            {
                // Cancel — back to WaitingForStart
                _state = LineState.WaitingForStart;
                _hasAnchor = false;
                PreviewPoints.Clear();
                _log.Info("Line cancelled, waiting for new anchor");
                return;
            }

            if (!TryGetTerrainPosition(out float3 rawCursorPos))
                return;

            float3 toMouse = rawCursorPos - _anchorPosition;
            float distXZ = math.length(new float2(toMouse.x, toMouse.z));

            // Update preview line (anchor to raw cursor)
            if (distXZ < MinAnchorDistance)
            {
                PreviewPoints.Clear();
                PreviewPoints.Add(_anchorPosition);
            }
            else
            {
                float spacing = GetBrushSpacing();
                PreviewPoints = LineCalculator.CalculatePointsAlongLine(
                    _anchorPosition, rawCursorPos, spacing);
            }

            // Ctrl+Click to lock direction (set B point)
            if (ctrlClicked && distXZ > MinAnchorDistance)
            {
                // Flatten to XZ plane — ignore height differences
                float3 xzDir = new float3(toMouse.x, 0f, toMouse.z);
                _lineDirection = math.normalize(xzDir);
                _state = LineState.Locked;

                // Compute initial constrained position
                float projection = math.dot(toMouse, _lineDirection);
                _constrainedPosition = _anchorPosition + _lineDirection * projection;
                _log.Info($"Direction locked (B): {_lineDirection}");
            }
        }

        /// <summary>
        /// Locked: direction A→B locked, cursor constrained to line.
        /// Normal left-click/drag paints terrain (game handles natively).
        /// Right-click: unlock direction, keep anchor A, re-aim.
        /// Ctrl+Click: reset, set new anchor A at click position.
        /// </summary>
        private void HandleLockedState(bool ctrlClicked, bool rightClicked)
        {
            if (ctrlClicked)
            {
                // Reset and set new anchor at click position
                if (TryGetTerrainPosition(out float3 pos))
                {
                    _anchorPosition = pos;
                    _hasAnchor = true;
                    _state = LineState.Guiding;
                    PreviewPoints.Clear();
                    _log.Info($"Reset — new anchor (A) at {_anchorPosition}");
                }
                return;
            }

            if (rightClicked)
            {
                // Unlock direction but keep anchor A — go back to Guiding to re-aim
                _state = LineState.Guiding;
                PreviewPoints.Clear();
                _log.Info("Direction unlocked — re-aim from same anchor");
                return;
            }

            if (!TryGetTerrainPosition(out float3 rawCursorPos))
                return;

            // Project raw cursor onto the locked line direction (XZ-flat)
            float3 toMouse = rawCursorPos - _anchorPosition;
            float projection = math.dot(toMouse, _lineDirection);
            _constrainedPosition = _anchorPosition + _lineDirection * projection;

            // Update preview line (anchor to constrained position)
            float lineSpacing = GetBrushSpacing();
            PreviewPoints = LineCalculator.CalculatePointsAlongLine(
                _anchorPosition, _constrainedPosition, lineSpacing);
        }

        // ── Common Actions ──

        /// <summary>Toggle straight line mode on/off.</summary>
        public void ToggleMode()
        {
            _toggleActive = !_toggleActive;

            if (_toggleActive)
            {
                _state = LineState.WaitingForStart;
                _hasAnchor = false;
                PreviewPoints.Clear();
                _log.Info("Straight line mode toggled ON");
            }
            else
            {
                ResetState();
                _log.Info("Straight line mode toggled OFF");
            }
        }

        /// <summary>Set mode active or inactive (for external callers).</summary>
        public void SetModeActive(bool active)
        {
            if (active == _toggleActive) return;
            ToggleMode();
        }

        private void ResetState()
        {
            _state = LineState.Disabled;
            _toggleActive = false;
            _hasAnchor = false;
            PreviewPoints.Clear();
        }

        // ── Action Resolution ──

        private void ResolveModifierAction()
        {
            if (_modifierActionResolved) return;
            _modifierActionResolved = true;

            try
            {
                if (ModSettings.Instance != null)
                {
                    _modifierAction = ModSettings.Instance.GetAction(ModSettings.kModifierAction);
                    if (_modifierAction != null)
                    {
                        _modifierAction.shouldBeEnabled = true;
                    }
                    else
                    {
                        _modifierActionResolved = false;
                    }
                }
                else
                {
                    _modifierActionResolved = false;
                }
            }
            catch (System.Exception e)
            {
                _log.Error(e, "Error resolving modifier action");
            }
        }

        private bool WasToggleJustPressed()
        {
            if (_modifierAction != null)
            {
                try
                {
                    if (_modifierAction.WasPressedThisFrame())
                        return true;
                }
                catch { }
            }

            if (Keyboard.current != null && Keyboard.current.lKey.wasPressedThisFrame)
                return true;

            return false;
        }

        // ── Utilities ──

        private bool IsLandscapingToolActive()
        {
            if (_toolSystem == null) return false;
            var activeTool = _toolSystem.activeTool;
            if (activeTool == null) return false;
            return activeTool is TerrainToolSystem;
        }

        private bool TryGetTerrainPosition(out float3 position)
        {
            position = float3.zero;

            try
            {
                if (_toolRaycastSystem != null)
                {
                    Game.Common.RaycastResult result;
                    if (_toolRaycastSystem.GetRaycastResult(out result))
                    {
                        position = result.m_Hit.m_HitPosition;
                        return true;
                    }
                }
            }
            catch (System.Exception e)
            {
                _log.Warn($"ToolRaycastSystem.GetRaycastResult failed: {e.Message}");
            }

            try
            {
                if (Camera.main != null && Mouse.current != null)
                {
                    var mousePos = Mouse.current.position.ReadValue();
                    var ray = Camera.main.ScreenPointToRay(
                        new Vector3(mousePos.x, mousePos.y, 0));

                    UnityEngine.RaycastHit unityHit;
                    if (UnityEngine.Physics.Raycast(ray, out unityHit, 10000f))
                    {
                        position = new float3(unityHit.point.x, unityHit.point.y, unityHit.point.z);
                        return true;
                    }
                }
            }
            catch { }

            return false;
        }

        private float GetBrushSpacing()
        {
            try
            {
                if (_toolSystem.activeTool is TerrainToolSystem terrainTool)
                {
                    var brushSizeField = typeof(TerrainToolSystem).GetField("m_BrushSize",
                        BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                    if (brushSizeField != null)
                    {
                        float brushSize = (float)brushSizeField.GetValue(terrainTool);
                        return math.max(1f, brushSize * 0.5f);
                    }
                }
            }
            catch { }

            return DefaultBrushSpacing;
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            Instance = null;
        }
    }
}
