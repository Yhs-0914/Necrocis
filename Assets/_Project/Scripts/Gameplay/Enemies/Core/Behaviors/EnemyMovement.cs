using System.Collections.Generic;
using UnityEngine;

namespace Necrocis
{
    public partial class EnemyController
    {
        private bool persistentPlayerAggro;
        private bool CanKeepPlayerAggro => config != null && !IsStationary && !IsBossEncounter
            && (Balance != null ? Balance.Current.Tier == MonsterTier.Normal
                : !config.isElite && (config.monsterDefinition == null || config.monsterDefinition.tier == MonsterTier.Normal));
        public bool HasLivingPlayerTarget => playerTransform != null && PlayerController.Instance != null
            && !PlayerController.Instance.IsDead;
        public bool HasPersistentPlayerAggro => persistentPlayerAggro && CanKeepPlayerAggro && !IsDead && HasLivingPlayerTarget;

        public bool IsPlayerInChaseRange()
        {
            if (!HasLivingPlayerTarget) return false;
            if (!ignoreMidBossArenaRestriction && (WorldQueries != null && WorldQueries.IsPlayerInsideLockedEncounter(playerTransform.position)))
            {
                return false;
            }

            if (HasPersistentPlayerAggro) return true;

            float chaseRadius = config.chaseRadius;
            if (chaseRadius < 0f
                || GetPlanarDistanceSqr(GetCurrentPosition(), playerTransform.position) > chaseRadius * chaseRadius)
            {
                return false;
            }

            // leash 안에 있는 플레이어만 추격
            float leashRadius = config.leashRadius;
            return leashRadius >= 0f
                && GetPlanarDistanceSqr(playerTransform.position, anchorPosition) <= leashRadius * leashRadius;
        }


        public bool IsPlayerInAttackRange()
        {
            if (!HasLivingPlayerTarget) return false;
            if (!ignoreMidBossArenaRestriction && (WorldQueries != null && WorldQueries.IsPlayerInsideLockedEncounter(playerTransform.position)))
            {
                return false;
            }
            if (!config.isRanged) return CanMeleeDamagePlayer(PlayerController.Instance);
            float effectiveAttackRange = config.attackRange;
            return effectiveAttackRange >= 0f
                && GetPlanarDistanceSqr(GetCurrentPosition(), playerTransform.position)
                    <= effectiveAttackRange * effectiveAttackRange;
        }


        public bool IsOutOfLeash()
        {
            if (HasPersistentPlayerAggro) return false;
            float leashRadius = config.leashRadius;
            return leashRadius < 0f
                || GetPlanarDistanceSqr(GetCurrentPosition(), anchorPosition) > leashRadius * leashRadius;
        }


        public bool IsIdleTimerExpired(float deltaTime)
        {
            idleTimer -= deltaTime;
            return idleTimer <= 0f;
        }


        public void ResetIdleTimer()
        {
            float min = Mathf.Min(config.idleDelayRange.x, config.idleDelayRange.y);
            float max = Mathf.Max(config.idleDelayRange.x, config.idleDelayRange.y);
            idleTimer = Random.Range(min, max);
        }


        public void PickWanderDestination()
        {
            if (TryPickWanderDestination(out Vector3 wanderDest))
            {
                SetDestination(wanderDest);
            }
        }


        private bool steeringAroundPlayer;

        public void SetChaseDestination()
        {
            if (playerTransform == null) return;
            steeringAroundPlayer = false;
            Vector3 chase = playerTransform.position;
            Vector3 current = GetCurrentPosition();
            chase.y = current.y;
            if (!IsBossEncounter && !IsElite && !IsCharger && !config.isRanged)
            {
                // Stable per-spawn lanes avoid steering jitter and leave the combat RNG untouched.
                int lane = (int)(unchecked((uint)GetInstanceID() + SpawnGeneration) % 3u) - 1;
                Vector3 approach = chase - current;
                float distance = approach.magnitude;
                float directRange = Mathf.Max(2f, config.attackRange + .75f);
                float offset = Mathf.Clamp((distance - directRange) * .42f, 0f, 2.2f);
                if (lane != 0 && offset > 0f)
                {
                    Vector3 flank = chase + Vector3.Cross(Vector3.up, approach / distance) * (offset * lane);
                    var world = WorldQueries;
                    if (world == null || !world.HasTerrain ||
                        (world.IsValidCell(world.WorldToCell(flank)) && world.IsWalkableCell(world.WorldToCell(flank))))
                    {
                        chase = flank;
                        steeringAroundPlayer = true;
                    }
                }
            }
            SetDestination(chase);
        }


        public void SetReturnDestination()
        {
            SetDestination(anchorPosition);
        }

        public bool MoveTowardDestination(float deltaTime)
        {
            if (statusEffectController != null && statusEffectController.IsStunned)
            {
                if (usingMoveAnimation)
                {
                    SetIdleAnimation();
                }
                return false;
            }

            if (!hasDestination) return false;

            Vector3 currentPosition = GetCurrentPosition();
            Vector3 separation = GetSeparationVector(currentPosition);

            Vector3 flatCurrent = new Vector3(currentPosition.x, 0f, currentPosition.z);
            Vector3 flatDestination = new Vector3(destination.x, 0f, destination.z);
            Vector3 toDestination = flatDestination - flatCurrent;
            float distance = toDestination.magnitude;

            if (distance <= Mathf.Max(0.01f, config.stoppingDistance))
            {
                hasDestination = false;
                return false; // 도착
            }

            Vector3 moveDirection = toDestination.normalized;
            if (separation.sqrMagnitude > 0.0001f)
            {
                Vector3 combined = moveDirection + separation * config.separationStrength;
                if (combined.sqrMagnitude > 0.0001f)
                {
                    moveDirection = combined.normalized;
                }
            }

            Vector3 step = moveDirection * (stats != null ? stats.MoveSpeed : 0f) * deltaTime;
            if (step.sqrMagnitude > toDestination.sqrMagnitude)
            {
                step = toDestination;
            }

            bool moved = TryMove(currentPosition, step);
            if (!moved && steeringAroundPlayer && currentState == EnemyChaseState.Instance && playerTransform != null)
            {
                Vector3 direct = playerTransform.position - currentPosition;
                direct.y = 0f;
                step = Vector3.ClampMagnitude(direct, step.magnitude);
                moved = TryMove(currentPosition, step);
            }
            if (!moved)
            {
                hasDestination = false;
                return false;
            }

            UpdateFacingFromVector(step);

            // 이동 애니메이션 전환
            if (!usingMoveAnimation)
            {
                SetMoveAnimation();
            }

            return true; // 아직 이동 중
        }

        public bool IsPatternPositionLocked { get; private set; }
        public void SetPatternPositionLocked(bool value) => IsPatternPositionLocked = value;

        public void ApplyKnockback(Vector3 worldDirection, float distance)
        {
            if (IsDead || IsPatternPositionLocked || distance <= 0f) return;

            Vector3 planarDirection = new Vector3(worldDirection.x, 0f, worldDirection.z);
            if (planarDirection.sqrMagnitude <= 0.0001f) return;

            planarDirection.Normalize();
            Vector3 displacement = planarDirection * distance;
            Vector3 currentPosition = GetCurrentPosition();
            bool moved = TryMove(currentPosition, displacement);
            if (moved)
            {
                hasDestination = false;
            }
        }

        internal Vector3 MovementPosition => GetCurrentPosition();

        internal void ApplyBoundedKnockback(Vector3 origin, Vector3 direction, float distance, Transform source)
        {
            if (IsDead || IsPatternPositionLocked || distance <= 0f || direction == Vector3.zero) return;

            Vector3 start = GetCurrentPosition();
            Bounds bounds = boxCollider != null && boxCollider.enabled
                ? boxCollider.bounds : new Bounds(start + Vector3.up * .4f, Vector3.one * .8f);
            Vector3 half = bounds.extents;
            var footprint = new Vector2(half.x, half.z);
            IEnemyWorldQueries world = WorldQueries;
            if (!EncounterSpatialQueries.CanPlayerTraverse(origin, start, Vector2.zero)
                || (world != null && !world.CanEnemyMove(origin, start, Vector2.zero)))
                return;

            // Check line of effect at body height before sweeping the enemy's footprint.
            Vector3 wave = start - origin;
            wave.y = 0;
            if (wave.sqrMagnitude > .000001f)
            {
                Vector3 waveOrigin = new Vector3(origin.x, bounds.center.y, origin.z);
                foreach (var hit in Physics.RaycastAll(waveOrigin, wave.normalized, wave.magnitude,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    if (Projectile.IsObstacleCollider(hit.collider, transform, source)) return;
            }

            // Keep a small gap above flat ground so an existing floor contact doesn't stop a horizontal sweep.
            half.y = Mathf.Max(.01f, half.y - .025f);
            foreach (var hit in Physics.BoxCastAll(bounds.center, half, direction, Quaternion.identity, distance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                if (Projectile.IsObstacleCollider(hit.collider, transform, source))
                    distance = Mathf.Min(distance, Mathf.Max(0, hit.distance - .01f));

            const float stepSize = .05f;
            Vector3 accepted = start;
            float ground = world != null && world.HasTerrain ? world.GetGroundHeight(start) : 0f;
            int steps = Mathf.CeilToInt(distance / stepSize);
            for (int step = 1; step <= steps; step++)
            {
                Vector3 next = start + direction * Mathf.Min(distance, step * stepSize);
                if (!EncounterSpatialQueries.CanPlayerTraverse(accepted, next, footprint)
                    || (world != null && !world.CanEnemyMove(accepted, next, footprint)))
                    break;
                if (world != null && world.HasTerrain && Mathf.Abs(world.GetGroundHeight(next) - ground) > .01f)
                    break;
                accepted = next;
            }
            if ((accepted - start).sqrMagnitude <= .000001f) return;
            MoveToPosition(accepted);
            hasDestination = false;
        }


        public void SetEncounterMovementExemption(bool ignore) => ignoreMidBossArenaRestriction = ignore;

        public void SetEncounterRole(EnemyEncounterRole role) => EncounterRole = role;

        public void ReinitializeStatsForEncounterRole()
        {
            if (config != null && stats != null) ConfigureStats();
        }

        // Compatibility for existing editor tools and external callers. Production spawns
        // pass role and movement exemption explicitly in their spawn context.
        public void SetIgnoreMidBossArenaRestriction(bool ignore)
        {
            bool changed = ignoreMidBossArenaRestriction != ignore;
            SetEncounterMovementExemption(ignore);
            SetEncounterRole(ignore ? EnemyEncounterRole.Boss : EnemyEncounterRole.Field);
            if (changed) ReinitializeStatsForEncounterRole();
        }


        public void SetAiSuppressed(bool suppressed)
        {
            if (aiSuppressed == suppressed)
            {
                return;
            }

            aiSuppressed = suppressed;
            hasDestination = false;
            attackAnimPlaying = false;

            if (suppressed)
            {
                SetIdleAnimation();
            }
        }


        public bool MoveByExternalPattern(Vector3 step)
        {
            if (IsDead || step.sqrMagnitude <= 0.000001f)
            {
                return false;
            }

            bool moved = TryMove(GetCurrentPosition(), step);
            if (!moved)
            {
                return false;
            }

            if (!attackAnimPlaying)
            {
                UpdateFacingFromVector(step);
            }

            if (!attackAnimPlaying && !usingMoveAnimation)
            {
                SetMoveAnimation();
            }

            return true;
        }

        // External boss choreography has already validated its movement against the map.
        // Keep the Rigidbody and spatial lookup in sync with its externally controlled pose.
        public void SetPositionFromExternalPattern(Vector3 position)
        {
            if (!IsDead) SetPosition(position);
        }

        public void StartCharge()
        {
            if (playerTransform == null || config == null) return;

            Vector3 toPlayer = playerTransform.position - GetCurrentPosition();
            toPlayer.y = 0f;
            if (toPlayer.sqrMagnitude < 0.0001f) return;

            chargeDirection = toPlayer.normalized;
            chargeElapsed = 0f;
            chargeCurrentSpeed = 0f;
            isCharging = true;

            UpdateFacingFromVector(chargeDirection);
        }

        public bool UpdateCharge(float deltaTime)
        {
            if (!isCharging || config == null) return false;

            chargeElapsed += deltaTime;

            // 가속 단계
            float accelTime = config.chargeAccelTime;
            if (chargeElapsed < accelTime)
            {
                chargeCurrentSpeed = Mathf.Lerp(0f, config.chargeSpeed, chargeElapsed / accelTime);
            }
            else
            {
                chargeCurrentSpeed = config.chargeSpeed;
            }

            // 이동
            Vector3 step = chargeDirection * chargeCurrentSpeed * deltaTime;
            Vector3 currentPos = GetCurrentPosition();
            bool moved = TryMove(currentPos, step);

            if (!moved)
            {
                isCharging = false;
                return false;
            }

            // 플레이어를 지나쳤는지 체크 (플레이어와의 거리가 다시 멀어지기 시작하면 종료)
            if (playerTransform != null && chargeElapsed > accelTime)
            {
                Vector3 toPlayer = playerTransform.position - GetCurrentPosition();
                toPlayer.y = 0f;
                // 돌진 방향과 플레이어 방향이 반대면 지나친 것
                if (Vector3.Dot(chargeDirection, toPlayer.normalized) < 0f)
                {
                    isCharging = false;
                    return false;
                }
            }

            // 최대 돌진 시간 (1.5초)
            if (chargeElapsed > 1.5f)
            {
                isCharging = false;
                return false;
            }

            return true;
        }

        public void EndCharge()
        {
            isCharging = false;
            chargeCurrentSpeed = 0f;
            chargeCooldownTimer = GetRearmCooldown(3f);
        }

        public void ApplyAggroBoost(float percentBoost)
        {
            ApplyLegacyAggroBoost(percentBoost);
        }

        public void RemoveAggroBoost()
        {
            RemoveLegacyAggroBoost();
        }

        public void ForceChasePlayer()
        {
            ForceLegacyAggroChase();
        }

        public void RemoveAllAggroEffects()
        {
            RemoveLegacyAggroEffects();
        }


        private void SetDestination(Vector3 targetPosition)
        {
            destination = targetPosition;
            hasDestination = true;
        }


        private bool TryPickWanderDestination(out Vector3 wanderDestination)
        {
            IEnemyWorldQueries world = WorldQueries;
            if (world == null || !world.HasTerrain)
            {
                wanderDestination = anchorPosition;
                return true;
            }

            for (int i = 0; i < 8; i++)
            {
                Vector2 offset = Random.insideUnitCircle * Mathf.Max(0f, config.wanderRadius);
                Vector3 candidate = anchorPosition + new Vector3(offset.x, 0f, offset.y);
                Vector2Int grid = world.WorldToCell(candidate);
                if (!world.IsValidCell(grid) || !world.IsWalkableCell(grid))
                    continue;

                candidate.y = world.GetGroundHeight(candidate) + config.heightOffset;
                wanderDestination = candidate;
                return true;
            }

            wanderDestination = anchorPosition;
            wanderDestination.y = world.GetGroundHeight(anchorPosition) + config.heightOffset;
            return true;
        }


        private bool TryMove(Vector3 currentPosition, Vector3 step)
        {
            IEnemyWorldQueries world = WorldQueries;
            Vector2 half = boxCollider != null ? new Vector2(boxCollider.bounds.extents.x, boxCollider.bounds.extents.z) : Vector2.one * .4f;
            bool Clear(Vector3 target) => world == null || world.CanEnemyMove(currentPosition, target, half);
            if (world == null || !world.HasTerrain)
            {
                if (!Clear(currentPosition + step)) return false;
                MoveToPosition(currentPosition + step);
                return true;
            }

            Vector3 targetPosition = currentPosition + step;
            if (Clear(targetPosition))
            {
                MoveToPosition(targetPosition);
                return true;
            }

            Vector3 moveX = new Vector3(step.x, 0f, 0f);
            Vector3 moveZ = new Vector3(0f, 0f, step.z);

            if (Mathf.Abs(step.x) >= Mathf.Abs(step.z))
            {
                if (moveX.sqrMagnitude > 0f && Clear(currentPosition + moveX))
                {
                    MoveToPosition(currentPosition + moveX);
                    return true;
                }
                if (moveZ.sqrMagnitude > 0f && Clear(currentPosition + moveZ))
                {
                    MoveToPosition(currentPosition + moveZ);
                    return true;
                }
            }
            else
            {
                if (moveZ.sqrMagnitude > 0f && Clear(currentPosition + moveZ))
                {
                    MoveToPosition(currentPosition + moveZ);
                    return true;
                }
                if (moveX.sqrMagnitude > 0f && Clear(currentPosition + moveX))
                {
                    MoveToPosition(currentPosition + moveX);
                    return true;
                }
            }

            return false;
        }

        private Vector3 GetSeparationVector(Vector3 currentPosition)
        {
            if (config == null || config.separationDistance <= 0f)
                return Vector3.zero;

            float maxDistanceSq = config.separationDistance * config.separationDistance;
            Vector3 separation = Vector3.zero;
            Vector2Int centerCell = ToSpatialCell(currentPosition);
            int searchRadius = Mathf.Max(1, Mathf.CeilToInt(config.separationDistance / SpatialHashCellSize));

            for (int x = -searchRadius; x <= searchRadius; x++)
            {
                for (int y = -searchRadius; y <= searchRadius; y++)
                {
                    Vector2Int cell = new Vector2Int(centerCell.x + x, centerCell.y + y);
                    if (!ActiveEnemyCells.TryGetValue(cell, out List<EnemyController> enemiesInCell))
                    {
                        continue;
                    }

                    for (int i = 0; i < enemiesInCell.Count; i++)
                    {
                        EnemyController other = enemiesInCell[i];
                        if (other == null || other == this || other.config == null) continue;

                        Vector3 delta = currentPosition - other.GetCurrentPosition();
                        delta.y = 0f;
                        float distanceSq = delta.sqrMagnitude;
                        if (distanceSq <= 0.0001f || distanceSq > maxDistanceSq) continue;

                        float distance = Mathf.Sqrt(distanceSq);
                        float weight = 1f - (distance / config.separationDistance);
                        separation += delta.normalized * weight;
                    }
                }
            }

            return separation;
        }


        private Vector3 GetCurrentPosition()
        {
            return body != null ? body.position : transform.position;
        }


        private void MoveToPosition(Vector3 position)
        {
            if (body != null)
            {
                body.position = position;
            }
            else
            {
                transform.position = position;
            }

            RegisterOrUpdateSpatialCell(position);
        }


        private void SetPosition(Vector3 position)
        {
            if (body != null)
            {
                body.position = position;
            }
            else
            {
                transform.position = position;
            }

            RegisterOrUpdateSpatialCell(position);
        }


        private static Vector2Int ToSpatialCell(Vector3 position)
        {
            return new Vector2Int(
                Mathf.FloorToInt(position.x / SpatialHashCellSize),
                Mathf.FloorToInt(position.z / SpatialHashCellSize));
        }


        private void RegisterOrUpdateSpatialCell(Vector3 position)
        {
            Vector2Int newCell = ToSpatialCell(position);
            if (isRegisteredInSpatialHash && newCell == currentSpatialCell)
            {
                return;
            }

            if (isRegisteredInSpatialHash)
            {
                UnregisterSpatialCell();
            }

            if (!ActiveEnemyCells.TryGetValue(newCell, out List<EnemyController> list))
            {
                list = new List<EnemyController>();
                ActiveEnemyCells.Add(newCell, list);
            }

            list.Add(this);
            currentSpatialCell = newCell;
            isRegisteredInSpatialHash = true;
        }


        private void UnregisterSpatialCell()
        {
            if (!isRegisteredInSpatialHash)
            {
                return;
            }

            if (ActiveEnemyCells.TryGetValue(currentSpatialCell, out List<EnemyController> list))
            {
                list.Remove(this);
                if (list.Count == 0)
                {
                    ActiveEnemyCells.Remove(currentSpatialCell);
                }
            }

            isRegisteredInSpatialHash = false;
        }


        private static float GetPlanarDistanceSqr(Vector3 a, Vector3 b)
        {
            float deltaX = a.x - b.x;
            float deltaZ = a.z - b.z;
            return deltaX * deltaX + deltaZ * deltaZ;
        }


        private float GetEffectiveMeleeAttackRange(PlayerController player)
        {
            if (config == null)
            {
                return 0f;
            }

            float bodyContactRange = GetMeleeContactRange(config.colliderSize, player);
            Vector3 activeAttackSize = config.expandColliderOnAttack
                ? config.attackColliderSize
                : config.colliderSize;
            float attackContactRange = GetMeleeContactRange(activeAttackSize, player);
            float minRange = Mathf.Max(0.25f, bodyContactRange);
            float maxRange = Mathf.Max(minRange, attackContactRange);

            if (config.attackRange <= 0f)
            {
                return maxRange;
            }

            return Mathf.Clamp(config.attackRange, minRange, maxRange);
        }


        private float GetMeleeContactRange(Vector3 localSize, PlayerController player)
        {
            Vector3 scaledSize = Vector3.Scale(localSize, Abs(transform.lossyScale));
            float enemyReach = Mathf.Max(scaledSize.x, scaledSize.z) * 0.5f;
            float playerRadius = GetPlayerPlanarRadius(player);
            return enemyReach + playerRadius + MeleeContactSkin(player);
        }


        private float MeleeContactSkin(PlayerController player)
        {
            float skin = (boxCollider != null ? boxCollider.contactOffset : 0) + (player != null && player.HitCollider != null ? player.HitCollider.contactOffset : 0);
            return Mathf.Min(.02f, Mathf.Max(0, skin)); // Only PhysX skin tolerance, not the former 0.2m reach bonus.
        }

        private static float GetPlayerPlanarRadius(PlayerController player)
        {
            if (player == null)
            {
                return 0.45f;
            }

            Collider playerCollider = player.HitCollider;

            if (playerCollider == null || !playerCollider.enabled)
            {
                return 0.45f;
            }

            Bounds bounds = playerCollider.bounds;
            return Mathf.Max(bounds.extents.x, bounds.extents.z);
        }

    }
}
