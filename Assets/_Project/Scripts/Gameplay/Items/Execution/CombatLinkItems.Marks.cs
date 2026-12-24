using UnityEngine;

namespace Necrocis
{
    public sealed partial class CombatLinkItems
    {
        // Follow the original enemy life, never the object that the pool assigns next.
        private readonly struct Mark
        {
            internal readonly EnemyHitLife Target;
            internal readonly double Until;
            internal readonly LineRenderer Line;

            internal Mark(EnemyHitLife target, double until, LineRenderer line)
            {
                Target = target;
                Until = until;
                Line = line;
            }

            internal bool Valid => Target.IsActiveCandidate && !Target.Enemy.IsDead;

            internal void Draw(bool stitch, float remaining)
            {
                if (Line == null) return;
                var body = Target.Enemy.StatusBody;
                var center = body != null ? body.bounds.center : Target.Enemy.transform.position + Vector3.up * .8f;
                var camera = DontStarveCamera.GetActiveCamera();
                Vector3 right = camera != null ? camera.transform.right : Vector3.right;
                Vector3 up = camera != null ? camera.transform.up : Vector3.up;
                if (stitch)
                {
                    var span = right * (.04f + .20f * Mathf.Clamp01(remaining / .4f));
                    center += up * .13f;
                    Line.SetPosition(0, center - span - up * .15f);
                    Line.SetPosition(1, center + span + up * .13f);
                    Line.SetPosition(2, center + span + up * .30f);
                    Line.SetPosition(3, center - span + up * .14f);
                    Line.SetPosition(4, center + span - up * .15f);
                }
                else
                {
                    center += up * ((body != null ? body.bounds.extents.y : .4f) + .28f);
                    Line.SetPosition(0, center - right * .17f);
                    Line.SetPosition(1, center - right * .09f + up * .09f);
                    Line.SetPosition(2, center + right * .09f - up * .09f);
                    Line.SetPosition(3, center + right * .17f);
                    Line.SetPosition(4, center + right * .09f + up * .09f);
                    Line.SetPosition(5, center - right * .09f - up * .09f);
                    Line.SetPosition(6, center - right * .17f);
                }
            }

            internal void Release()
            {
                if (Line == null) return;
                Line.gameObject.SetActive(false);
                Destroy(Line.gameObject);
            }
        }

        private void MarkPair(long id, EnemyHitLife target)
        {
            var line = pairedTargets.TryGetValue(id, out var prior) && prior.Line != null ? prior.Line
                : MakeLine(transform, "108 Paired nerve", new Color(.64f, .95f, 1f), .045f, 7);
            var mark = new Mark(target, Now + 5, line);
            pairedTargets[id] = mark;
            mark.Draw(false, 5);
        }

        private void RemoveMark(long id)
        {
            if (pairedTargets.Remove(id, out var mark)) mark.Release();
        }

        private void TickMarks()
        {
            if (pairedTargets.Count == 0) return;
            expiredMarks.Clear();
            foreach (var pair in pairedTargets)
            {
                var mark = pair.Value;
                if (!mark.Valid || Now >= mark.Until) expiredMarks.Add(pair.Key);
                else mark.Draw(false, (float)(mark.Until - Now));
            }
            foreach (long id in expiredMarks) RemoveMark(id);
        }

        private void ClearMarks()
        {
            foreach (var mark in pairedTargets.Values) mark.Release();
            pairedTargets.Clear();
        }

        private readonly struct DeferredHit
        {
            internal readonly Mark Stitch;
            internal readonly float Damage;

            internal DeferredHit(Mark stitch, float damage)
            {
                Stitch = stitch;
                Damage = damage;
            }
        }

        private void AttachSuture(EnemyHitLife life, float damage)
        {
            var line = MakeLine(transform, "093 Suture", new Color(1f, .92f, .73f), .035f, 5);
            var stitch = new Mark(life, Now + .4, line);
            stitch.Draw(true, .4f);
            deferred.Add(new DeferredHit(stitch, damage));
        }

        private void TickSutures()
        {
            for (int i = deferred.Count - 1; i >= 0; i--)
            {
                if (i >= deferred.Count) continue;
                var hit = deferred[i];
                var stitch = hit.Stitch;
                if (stitch.Valid && Now < stitch.Until)
                {
                    stitch.Draw(true, (float)(stitch.Until - Now));
                    continue;
                }
                deferred.RemoveAt(i);
                stitch.Release();
                if (stitch.Valid && Has(PlayerItemIds.SutureStingerId))
                    stitch.Target.Enemy.TakeResolvedItemDamage(hit.Damage, Source(PlayerItemIds.SutureStingerId));
            }
        }

        private void ClearSutures()
        {
            foreach (var hit in deferred) hit.Stitch.Release();
            deferred.Clear();
        }
    }
}
