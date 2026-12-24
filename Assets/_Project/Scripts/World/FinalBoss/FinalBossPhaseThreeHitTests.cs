#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections.Generic;
using UnityEngine;

namespace Necrocis
{
    public sealed partial class FinalBossPhaseThreeController
    {
        internal static bool ShowHitTests { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetHitTests() => ShowHitTests = false;

        // The effect root owns the renderers. Reuse them across attacks, including simultaneous volleys.
        private sealed class TestLine
        {
            public LineRenderer Line;
            public int Frame;
            public float Until;
            public bool Busy => Frame == Time.frameCount || Until > Time.time;
        }

        private readonly List<TestLine> testLines = new List<TestLine>();
        private static readonly Color AttackOutline = new Color(1f, .08f, .12f);

        private LineRenderer TestOutline(int count, Color color, bool loop = true, float linger = 0f)
        {
            TestLine slot = null;
            foreach (var candidate in testLines)
                if (!candidate.Busy) { slot = candidate; break; }
            if (slot == null)
            {
                slot = new TestLine { Line = FinalBossNeuralVfx.CreateLine(EffectRoot, "PhaseIII_HitTest", .075f, 6000) };
                testLines.Add(slot);
            }
            slot.Frame = Time.frameCount;
            slot.Until = Time.time + linger;
            var line = slot.Line;
            line.enabled = true;
            line.loop = loop;
            line.positionCount = count;
            line.startColor = line.endColor = color;
            return line;
        }

        private void RefreshHitTests()
        {
            foreach (var slot in testLines)
            {
                if (!ShowHitTests) slot.Until = 0f;
                slot.Line.enabled = ShowHitTests && slot.Busy;
                if (slot.Line.enabled && slot.Frame != Time.frameCount)
                    slot.Line.startColor = slot.Line.endColor = Color.yellow;
            }
            if (!ShowHitTests || EffectRoot == null) return;
            var player = PlayerController.Instance;
            if (player != null && !player.IsDead)
            {
                Vector3 center = Floor(player.GroundHitPoint);
                CrossStroke(center, Vector3.right * .29f);
                CrossStroke(center, Vector3.forward * .29f);
            }
            if (collapseStarted && TimeRemaining > 0f)
            {
                var edge = TestOutline(4, Color.green);
                edge.SetPosition(0, Floor(new Vector3(safeArea.xMin, 0, safeArea.yMin)));
                edge.SetPosition(1, Floor(new Vector3(safeArea.xMax, 0, safeArea.yMin)));
                edge.SetPosition(2, Floor(new Vector3(safeArea.xMax, 0, safeArea.yMax)));
                edge.SetPosition(3, Floor(new Vector3(safeArea.xMin, 0, safeArea.yMax)));
            }
        }

        private void CrossStroke(Vector3 center, Vector3 offset)
        {
            var stroke = TestOutline(2, Color.cyan, false);
            stroke.SetPosition(0, center - offset);
            stroke.SetPosition(1, center + offset);
        }

        private void DrawTestLane(Vector3 origin, Vector3 direction, float start, float end, float halfWidth)
        {
            if (end < start) return;
            Vector3 a = Floor(origin + direction * start), b = Floor(origin + direction * end);
            Vector3 side = Vector3.Cross(Vector3.up, direction) * halfWidth;
            var line = TestOutline(4, AttackOutline);
            line.SetPosition(0, a - side);
            line.SetPosition(1, a + side);
            line.SetPosition(2, b + side);
            line.SetPosition(3, b - side);
        }

        private void DrawTestImpact(Transform area)
        {
            var line = TestOutline(48, AttackOutline, linger: .25f);
            for (int i = 0; i < 48; i++)
            {
                float angle = i * Mathf.PI / 24f;
                line.SetPosition(i, area.TransformPoint(new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle))));
            }
        }

        // Swept capsule in the current player's reference frame, including relative motion.
        internal void DrawTestProjectile(Vector3 start, Vector3 end, float radius)
        {
            Vector3 axis = Flat(end - start).normalized;
            if (axis == Vector3.zero) axis = Vector3.forward;
            Vector3 side = Vector3.Cross(Vector3.up, axis);
            start = Floor(start);
            end = Floor(end);
            var line = TestOutline(26, AttackOutline);
            for (int i = 0; i <= 12; i++)
            {
                float angle = i * Mathf.PI / 12f;
                Vector3 offset = (side * Mathf.Cos(angle) + axis * Mathf.Sin(angle)) * radius;
                line.SetPosition(i, end + offset);
                line.SetPosition(i + 13, start - offset);
            }
        }
    }
}
#endif
