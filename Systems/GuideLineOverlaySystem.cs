using Colossal.Mathematics;
using Game;
using Game.Rendering;
using StraightLandscaper.Settings;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

namespace StraightLandscaper.Systems
{
    /// <summary>
    /// Renders guide line overlays using CS2's native OverlayRenderSystem.
    /// This produces game-native looking overlays (same system used for road placement,
    /// zoning guides, etc.) with zero manual mesh building.
    ///
    /// v3.2: Replaces the old MonoBehaviour Graphics.DrawMesh approach with native overlays.
    /// </summary>
    public partial class GuideLineOverlaySystem : GameSystemBase
    {
        private OverlayRenderSystem.Buffer _overlayBuffer;

        // Colors
        private static readonly Color GuidingColor = new Color(0f, 0.8f, 1f, 0.7f);    // Cyan, semi-transparent
        private static readonly Color LockedColor = new Color(0.2f, 1f, 0.4f, 0.8f);     // Green, slightly more opaque

        // Sizes (world units — the overlay system handles camera scaling automatically)
        private const float LineWidth = 2f;
        private const float DashLength = 4f;
        private const float GapLength = 2f;
        private const float AnchorCircleRadius = 3f;
        private const float EndpointCircleRadius = 2f;
        private const float LockedLineExtension = 500f; // Extend locked line far in both directions

        protected override void OnCreate()
        {
            base.OnCreate();
            _overlayBuffer = World.GetOrCreateSystemManaged<OverlayRenderSystem>().GetBuffer(out var _);
            Mod.log.Info("GuideLineOverlaySystem created (native OverlayRenderSystem, v3.2)");
        }

        protected override void OnUpdate()
        {
            var lineSystem = StraightLineSystem.Instance;
            if (lineSystem == null) return;

            // Only render in Guiding and Locked states
            if (lineSystem.State != StraightLineSystem.LineState.Guiding &&
                lineSystem.State != StraightLineSystem.LineState.Locked)
                return;

            // Check settings
            var settings = ModSettings.Instance;
            if (settings == null || !settings.ShowGuideLine)
                return;

            if (lineSystem.State == StraightLineSystem.LineState.Guiding)
            {
                DrawGuidingOverlay(lineSystem);
            }
            else if (lineSystem.State == StraightLineSystem.LineState.Locked)
            {
                DrawLockedOverlay(lineSystem);
            }
        }

        private void DrawGuidingOverlay(StraightLineSystem lineSystem)
        {
            float3 anchorPos = lineSystem.StartPosition;

            // Get cursor position from preview points
            var previewPoints = lineSystem.PreviewPoints;
            if (previewPoints == null || previewPoints.Count < 2)
                return;

            float3 cursorPos = previewPoints[previewPoints.Count - 1];

            // Dashed line from anchor to cursor
            _overlayBuffer.DrawDashedLine(
                GuidingColor,
                new Line3.Segment(anchorPos, cursorPos),
                LineWidth,
                DashLength,
                GapLength);

            // Circle at anchor (A) — slightly larger
            _overlayBuffer.DrawCircle(GuidingColor, anchorPos, AnchorCircleRadius);

            // Circle at cursor position
            _overlayBuffer.DrawCircle(GuidingColor, cursorPos, EndpointCircleRadius);
        }

        private void DrawLockedOverlay(StraightLineSystem lineSystem)
        {
            float3 anchorPos = lineSystem.StartPosition;
            float3 direction = lineSystem.LineDirection;

            // Extend the locked line far in both directions from the anchor
            float3 lineStart = anchorPos - direction * LockedLineExtension;
            float3 lineEnd = anchorPos + direction * LockedLineExtension;

            // Solid line along the locked direction
            _overlayBuffer.DrawLine(
                LockedColor,
                new Line3.Segment(lineStart, lineEnd),
                LineWidth);

            // Circle at anchor (A) — slightly larger
            _overlayBuffer.DrawCircle(LockedColor, anchorPos, AnchorCircleRadius);

            // Circle at constrained cursor position (B / current cursor)
            float3 constrainedPos = lineSystem.ConstrainedPosition;
            _overlayBuffer.DrawCircle(LockedColor, constrainedPos, EndpointCircleRadius);
        }
    }
}
