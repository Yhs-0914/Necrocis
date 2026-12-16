using UnityEngine;
using UnityEngine.Pool;
namespace Necrocis
{
    internal interface IItemKillActions
    {
        ItemKillEffectSettings Settings { get; }
        bool IsActiveAndEnabled { get; }
        PeriodicItemEffects InfectionDots { get; }
        bool HasItem(string id);
        bool HasCachedMacrophage { get; }
        bool HasCachedGluttonous { get; }
        Vector3 OwnerVisualCenter { get; }
        System.Collections.Generic.List<EnemyController> SharedTargets { get; }
        EnemyController FindClosestEnemy(Vector3 center,float radius,System.Collections.Generic.List<EnemyController> excluded);
        HealthEffectSource GetItemHealthEffectSource(string id,string effect);
        void SpawnElectricChainVisual(ElectricChainFlash.Contact from, ElectricChainFlash.Contact to, int hop);
        void SpawnParasiticBombVisual(Vector3 center,float radius);
        void SpawnInfectedHost(EnemyController enemy);
        bool CanGrowBloodContract { get; }
        int BloodContractPeriod { get; }
        int BloodContractMaximum { get; }
        float BloodContractGain { get; }
        bool HasStatsOwner { get; }
        CharacterStats Recipient { get; }
        void GrantBloodContractHealth(float gain);
    }
    internal sealed class ItemKillEffects
    {
        private readonly IItemKillActions actions;
        private readonly BloodContractRuntime blood;
        private readonly ItemKillEffectState state;
        internal ItemKillEffects(IItemKillActions actions, BloodContractRuntime blood, ItemKillEffectState state) { this.actions=actions; this.blood=blood; this.state=state; }
        private bool processingKillEffects;
        internal void NotifyDefeated(EnemyController enemy, bool allowHostSpawn = true, EnemyLogicalLife dualStatusLife = null)
        {
            Vector3? origin = enemy != null ? enemy.transform.position : (Vector3?)null;
            bool nestedKill = processingKillEffects;
            processingKillEffects = true;
            try
            {
                // The contract counts both the primary defeat and any resulting item kills.
                if (actions.CanGrowBloodContract && blood.RecordKill(actions.BloodContractPeriod, actions.BloodContractMaximum))
                    actions.GrantBloodContractHealth(actions.BloodContractGain);
                // A due infection tick can settle inside another status application.
                if (nestedKill && !actions.InfectionDots.Owns(EnemyDefeatBindings.PlayerKillSource)) return;
                if (dualStatusLife != null && actions.IsActiveAndEnabled && actions.HasItem(PlayerItemIds.SerumLeechId))
                    state.serumLeech.RecordKill(dualStatusLife, actions, Time.timeAsDouble);
                if (enemy != null && enemy.DefeatStatus.ColdBloomOrigin is Vector3 bloomOrigin
                    && actions.IsActiveAndEnabled && actions.Recipient != null && !actions.Recipient.IsDead
                    && actions.HasItem(PlayerItemIds.ColdBloomId))
                    state.coldBloom.TrySpread(bloomOrigin, Time.timeAsDouble);
                HandleDefeated(enemy, origin, allowHostSpawn);
            }
            finally { processingKillEffects = nestedKill; }
        }

        private void HandleDefeated(EnemyController enemy, Vector3? origin, bool allowHostSpawn)
        {
            if (allowHostSpawn) actions.SpawnInfectedHost(enemy);
            TriggerElectricNeuralNetwork(enemy);
            if (origin.HasValue) TriggerInfectionTransference(origin.Value);
            TriggerMacrophageBuff();
            TriggerGluttonousOrganBuff();
            if (origin.HasValue) TriggerParasiticBomb(origin.Value);
        }
        internal void TriggerElectricNeuralNetwork(EnemyController defeatedEnemy)
        {
            if (!actions.IsActiveAndEnabled || state.applyingElectricChain || !actions.HasItem(PlayerItemIds.ElectricNeuralNetworkId) || defeatedEnemy == null)
            {
                return;
            }

            if (Time.timeAsDouble < state.electricChainNextReadyTime)
            {
                return;
            }

            Vector3 previousPosition = defeatedEnemy.transform.position;
            int maxHits = Mathf.Max(1, actions.Settings.electricChainMaxHits);
            float radius = Mathf.Max(0.1f, actions.Settings.electricChainRadius);
            float damage = actions.Settings.electricChainDamage;
            if (damage <= 0f)
            {
                return;
            }

            HealthEffectSource source = actions.GetItemHealthEffectSource(PlayerItemIds.ElectricNeuralNetworkId, "chain");
            state.applyingElectricChain = true;
            uint lifetimeVersion = state.electricChainLifetimeVersion;
            state.electricChainCandidates.Clear();
            try
            {
                // Keep this activation independent from other kill effects and new spawns.
                var enemies = EnemyController.ActiveEnemyControllers;
                for (int i = 0; i < enemies.Count; i++)
                {
                    EnemyController enemy = enemies[i];
                    if (ItemEnemyQueries.IsTargetable(enemy))
                    {
                        state.electricChainCandidates.Add((enemy, enemy.SpawnGeneration));
                    }
                }

                int hitCount = 0;
                var previousContact = new ElectricChainFlash.Contact(defeatedEnemy);
                while (hitCount < maxHits && lifetimeVersion == state.electricChainLifetimeVersion
                    && actions.IsActiveAndEnabled && actions.HasItem(PlayerItemIds.ElectricNeuralNetworkId))
                {
                    int closestIndex = -1;
                    float bestDistanceSqr = float.PositiveInfinity;
                    for (int i = 0; i < state.electricChainCandidates.Count; i++)
                    {
                        var candidate = state.electricChainCandidates[i];
                        if (!IsElectricChainCandidateCurrent(candidate)) continue;
                        Vector3 delta = candidate.enemy.transform.position - previousPosition;
                        delta.y = 0f;
                        float distanceSqr = delta.sqrMagnitude;
                        if (distanceSqr > radius * radius || distanceSqr >= bestDistanceSqr) continue;
                        bestDistanceSqr = distanceSqr;
                        closestIndex = i;
                    }
                    if (closestIndex < 0) break;

                    var targetSnapshot = state.electricChainCandidates[closestIndex];
                    state.electricChainCandidates.RemoveAt(closestIndex);
                    EnemyController target = targetSnapshot.enemy;
                    Vector3 targetPosition = target.transform.position;
                    if (hitCount == 0)
                    {
                        // Reserve before damage can synchronously enter another kill callback.
                        state.electricChainNextReadyTime = Time.timeAsDouble + Mathf.Max(0f, actions.Settings.electricChainCooldown);
                    }
                    var contact = new ElectricChainFlash.Contact(target);
                    actions.SpawnElectricChainVisual(previousContact, contact, hitCount);
                    hitCount++;
                    if (lifetimeVersion != state.electricChainLifetimeVersion || !actions.IsActiveAndEnabled || !actions.HasItem(PlayerItemIds.ElectricNeuralNetworkId)) break;
                    if (!IsElectricChainCandidateCurrent(targetSnapshot)) continue;
                    target.TakeDamageWithCustomImpact(damage, source);
                    previousPosition = targetPosition;
                    previousContact = contact;
                }
            }
            finally
            {
                state.electricChainCandidates.Clear();
                state.applyingElectricChain = false;
            }
        }

        private static bool IsElectricChainCandidateCurrent((EnemyController enemy, uint generation) candidate)
        {
            return ItemEnemyQueries.IsTargetable(candidate.enemy) && candidate.enemy.SpawnGeneration == candidate.generation;
        }

        internal void TriggerInfectionTransference(Vector3 origin)
        {
            if (!actions.IsActiveAndEnabled || !actions.HasItem(PlayerItemIds.InfectionTransferenceId)
                || Time.timeAsDouble < state.infectionTransferNextReadyTime) return;

            var settings = actions.Settings;
            var selected = actions.SharedTargets;
            selected.Clear();
            for (int i = 0; i < Mathf.Max(1, settings.infectionTransferMaxTargets); i++)
            {
                var target = actions.FindClosestEnemy(origin, settings.infectionTransferRadius, selected);
                if (target == null) break;
                selected.Add(target);
            }
            if (selected.Count == 0) return;

            // Reserve the cooldown and snapshot the selected lives before a due tick can dispatch another kill.
            using var targets = EnemyHitLife.CaptureOwned(selected);
            selected.Clear();
            state.infectionTransferNextReadyTime = Time.timeAsDouble + Mathf.Max(0f, settings.infectionTransferCooldown);
            var dots = actions.InfectionDots;
            var token = dots.AcquisitionFor(PlayerItemIds.InfectionTransferenceId);
            for (int i = 0; i < targets.Length && !token.Retired; i++)
            {
                var life = targets[i];
                if (!life.IsActiveCandidate || life.Enemy.IsDead) continue;
                dots.ApplyOwned(life.Enemy, token, settings.infectionTransferDuration,
                    settings.infectionTransferTickInterval, settings.infectionTransferTickDamage, origin);
            }
        }

        internal void TriggerMacrophageBuff()
        {
            if (!actions.HasItem(PlayerItemIds.MacrophageId) || !actions.HasStatsOwner || actions.Recipient == null)
            {
                return;
            }

            var settings = actions.Settings;
            state.Macrophage.RegisterKill(actions.Recipient, settings.macrophageMaxStacks,
                settings.macrophageDuration, settings.macrophageAttackBonusPerStack);
        }

        internal void TriggerGluttonousOrganBuff()
        {
            if (!actions.HasItem(PlayerItemIds.GluttonousOrganId) || !actions.HasStatsOwner || actions.Recipient == null)
            {
                return;
            }

            var settings = actions.Settings;
            state.GluttonousOrgan.RegisterKill(actions.Recipient, settings.gluttonousOrganMaxStacks,
                settings.gluttonousOrganDuration, settings.gluttonousOrganMoveBonusPerStack);
        }

        private void TriggerParasiticBomb(Vector3 center)
        {
            if (!actions.HasItem(PlayerItemIds.ParasiticBombId) || !actions.HasStatsOwner || actions.Recipient.IsDead)
                return;

            var settings = actions.Settings;
            float chance = Mathf.Clamp01(settings.parasiticBombChance);
            if (chance <= 0f || (chance < 1f && UnityEngine.Random.value >= chance)) return;

            float radius = Mathf.Max(0.1f, settings.parasiticBombRadius);
            float damage = Mathf.Max(0f, actions.Recipient.AttackPower) * Mathf.Max(0f, settings.parasiticBombDamageMultiplier);
            if (damage > 0f)
            {
                using var hits = EnemyHitSnapshot.SphereOwned(center, radius, ~0, ref state.parasiticBombHitBuffer);
                var source = actions.GetItemHealthEffectSource(PlayerItemIds.ParasiticBombId, "explosion");
                using var recipients = HashSetPool<EnemyController>.Get(out var seen);
                for (int i = 0; i < hits.Length; i++)
                {
                    var hit = hits.Buffer[i];
                    var enemy = hit.Enemy;
                    if (!hit.IsCurrent || !hit.Collider.enabled || !hit.Collider.gameObject.activeInHierarchy
                        || enemy == null || enemy.IsDead || !EnemyReceivingShape.IntersectsSphere(enemy, center, radius)
                        || !seen.Add(enemy))
                        continue;
                    enemy.TakeDamage(damage, source);
                }
            }
            actions.SpawnParasiticBombVisual(center, radius);
        }

        internal void UpdateKillChainBuffs()
        {
            state.Macrophage.Expire(actions.Recipient, actions.HasCachedMacrophage);
            state.GluttonousOrgan.Expire(actions.Recipient, actions.HasCachedGluttonous);
        }
    }
}
