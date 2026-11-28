using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Necrocis
{
    public partial class PlayerAttack
    {
        private readonly struct ProliferationRoll
        {
            private readonly float ratio;
            public readonly HealthEffectSource Source;
            public bool Enabled => ratio > 0f;

            public ProliferationRoll(float ratio, HealthEffectSource source)
            {
                this.ratio = ratio;
                Source = source;
            }

            public BasicAttackDamage Scale(BasicAttackDamage damage) => damage.ScaleAuthored(ratio);
        }

        private ProliferationRoll RollProliferation(bool beam)
        {
            if (!HasItemEffects || !itemEffects.RollCellProliferation()) return default;
            return new ProliferationRoll(itemEffects.CellProliferationDamageMultiplier,
                itemEffects.GetItemHealthEffectSource(PlayerItemIds.CellProliferationId, beam ? "beam" : "projectile"));
        }

        private IEnumerator FireCellProliferationVolleyDelayed(Vector3 direction, BasicAttackDamage reservedDamage, float range, Vector3? localMuzzle, ExplosionAttackProfile explosion, HealthEffectSource source, float powerSize)
        {
            uint reservationVersion = volleyReservationVersion;
            int sceneHandle = SceneManager.GetActiveScene().handle;
            if (cellProliferationDelay > 0f)
            {
                yield return new WaitForSeconds(cellProliferationDelay);
            }

            if (!HasItemEffects || !CanFireReservedVolley(reservationVersion, sceneHandle))
            {
                yield break;
            }

            FireProjectileVolleyFromSource(
                direction,
                reservedDamage,
                range,
                source, localMuzzle.HasValue ? transform.TransformPoint(localMuzzle.Value) : (Vector3?)null, explosion, RollAccuracyOffset(), powerSize, auxiliary: true);
        }

        private IEnumerator FireReservedBeamVolley(Vector3 facing, BasicAttackDamage reservedDamage, float range,
            HealthEffectSource source, BeamAttackProfile profile, ExplosionAttackProfile explosion, Vector3? localMouth)
        {
            uint reservationVersion = volleyReservationVersion;
            int sceneHandle = SceneManager.GetActiveScene().handle;
            if (cellProliferationDelay > 0f)
            {
                yield return new WaitForSeconds(cellProliferationDelay);
            }

            if (!CanFireReservedVolley(reservationVersion, sceneHandle))
            {
                yield break;
            }

            Vector3? mouth = localMouth.HasValue ? transform.TransformPoint(localMouth.Value) : (Vector3?)null;
            if (mouth.HasValue && Vector3.Dot(facing, GetAttackDirection()) > .9999f)
                mouth = CurrentBeamMuzzle() ?? mouth;
            FireBeamVolleyWithProfile(facing, reservedDamage, range, default, source, profile, explosion,
                RollAccuracyOffset(), mouth, rollDamage: false, auxiliary: true);
        }
    }
}
