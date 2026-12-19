using UnityEngine;

namespace Necrocis
{
    public sealed partial class CombatLinkItems
    {
        private const double ReflexDuration = 3;
        private const double ReturnWindow = 3;
        private const double ReturnLock = .25;
        private const float ReturnDistance = 8f;
        private const float ReturnDuration = .12f;

        private SkillCast returnCast;
        private double returnExpires, returnReady;
        private Vector3 returnStart;
        private float returnElapsed;
        private MovementExecutionLease returnLease;
        private SpriteRenderer afterimage;
        private LineRenderer thread, nerve;
        private double reflexArmedAt;

        private void SetValve(bool active) => GetComponent<PlayerClassSkillController>()?.SetMedullaValve(active);

        private void ArmReflex()
        {
            if (!Ready(PlayerItemIds.ReflexGanglionId)) return;
            var state = states[PlayerItemIds.ReflexGanglionId];
            if (state.WindowUntil > Now) return;
            reflexArmedAt = Now;
            state.WindowUntil = Now + ReflexDuration;
        }

        private bool ConsumeReflex(double time)
        {
            if (!Has(PlayerItemIds.ReflexGanglionId)) return false;
            var state = states[PlayerItemIds.ReflexGanglionId];
            if (time < reflexArmedAt || time >= state.WindowUntil || time < state.ReadyAt) return false;
            ClearReflex();
            Cooldown(PlayerItemIds.ReflexGanglionId, ReflexDuration);
            return true;
        }

        private void ClearReflex()
        {
            reflexArmedAt = 0;
            if (states.TryGetValue(PlayerItemIds.ReflexGanglionId, out var state)) state.WindowUntil = 0;
            if (nerve != null) nerve.enabled = false;
        }

        private void MarkReturn(SkillCast cast)
        {
            CancelReturn();
            returnCast = cast;
            returnExpires = Now + ReturnWindow;
            returnReady = double.PositiveInfinity;
            var source = player.AuthoredSpriteRenderer;
            if (source == null || source.sprite == null) return;
            afterimage = new GameObject("106 Residual muscle").AddComponent<SpriteRenderer>();
            afterimage.sprite = source.sprite;
            afterimage.flipX = source.flipX;
            afterimage.flipY = source.flipY;
            afterimage.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
            afterimage.transform.localScale = source.transform.lossyScale;
            afterimage.sortingLayerID = source.sortingLayerID;
            afterimage.sortingOrder = source.sortingOrder - 1;
            thread = MakeLine(afterimage.transform, "Return thread", new Color(1f, .21f, .29f, .72f), .025f, 2);
            DrawReturn();
        }

        private void FinishReturnCast(SkillCast cast)
        {
            // End of the character action, independent of the life of an arrow.
            if (ReferenceEquals(returnCast, cast)) returnReady = Now + ReturnLock;
        }

        private bool HasReturn => returnCast != null && returnLease == null
            && Now < returnExpires && returnCast.Has(PlayerItemIds.ResidualMuscleId);

        internal bool CanReturn => HasReturn && Now >= returnReady
            && !player.MovementExecutions.BlocksOrdinaryInput
            && FlatDistance(player.MotorPosition, returnCast.Origin) <= ReturnDistance
            && player.CanRetraceTo(returnCast.Origin);

        internal bool HandleReturnInput()
        {
            if (!HasReturn) return false;
            // A rejected re-entry keeps the anchor until the original deadline.
            if (!CanReturn) return true;
            returnLease = player.MovementExecutions.TryAcquire(this);
            if (returnLease == null) return true;
            returnStart = player.MotorPosition;
            returnElapsed = 0;
            return true;
        }

        private void FixedUpdate()
        {
            if (returnLease == null) return;
            if (!returnLease.IsActive || !returnCast.Has(PlayerItemIds.ResidualMuscleId)
                || player.IsBossDisplaced || !player.isActiveAndEnabled)
            {
                CancelReturn();
                return;
            }
            if (GetComponent<PlayerClassSkillController>().IsPauseSuspended) return;
            returnElapsed = Mathf.Min(ReturnDuration, returnElapsed + Time.fixedDeltaTime);
            var next = Vector3.Lerp(returnStart, returnCast.Origin, returnElapsed / ReturnDuration);
            if (!player.TryRetraceStep(next) || returnElapsed >= ReturnDuration) CancelReturn();
        }

        private void CancelReturn()
        {
            returnLease?.Dispose();
            returnLease = null;
            returnCast = null;
            if (afterimage != null)
            {
                afterimage.gameObject.SetActive(false);
                Destroy(afterimage.gameObject);
            }
            afterimage = null;
            thread = null;
        }

        private void TickSkillLinks()
        {
            if (returnCast != null)
            {
                if (returnLease == null && !HasReturn) CancelReturn();
                else DrawReturn();
            }
            bool charged = states.TryGetValue(PlayerItemIds.ReflexGanglionId, out var state) && Now < state.WindowUntil;
            if (!charged)
            {
                if (nerve != null) nerve.enabled = false;
                return;
            }
            var body = player.AuthoredSpriteRenderer;
            if (body == null || body.sprite == null) return;
            if (nerve == null) nerve = MakeLine(transform, "101 Reflex", new Color(.65f, 1f, .83f), .035f, 5);
            nerve.enabled = true;
            Vector3 right = body.transform.right, up = body.transform.up;
            var top = body.bounds.center + up * (body.bounds.extents.y + .19f);
            nerve.SetPosition(0, top - right * .16f);
            nerve.SetPosition(1, top - right * .065f + up * .09f);
            nerve.SetPosition(2, top - up * .035f);
            nerve.SetPosition(3, top + right * .065f + up * .09f);
            nerve.SetPosition(4, top + right * .16f);
        }

        private void DrawReturn()
        {
            if (afterimage == null || player.AuthoredSpriteRenderer == null) return;
            float fade = returnLease == null ? Mathf.Clamp01((float)(returnExpires - Now) / .25f)
                : 1f - returnElapsed / ReturnDuration;
            afterimage.color = new Color(1f, .23f, .28f, .52f * fade);
            thread.SetPosition(0, afterimage.bounds.center);
            thread.SetPosition(1, player.AuthoredSpriteRenderer.bounds.center);
            thread.widthMultiplier = .025f * fade;
        }

        private static LineRenderer MakeLine(Transform parent, string label, Color color, float width, int count)
        {
            var line = new GameObject(label).AddComponent<LineRenderer>();
            line.transform.SetParent(parent, false);
            line.sharedMaterial = CombatVfxResources.GetLineMaterial();
            line.useWorldSpace = true;
            line.startColor = line.endColor = color;
            line.widthMultiplier = width;
            line.positionCount = count;
            line.sortingOrder = 5310;
            return line;
        }
    }
}
