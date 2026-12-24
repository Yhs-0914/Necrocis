using System;
using System.Collections.Generic;
using UnityEngine;

namespace Necrocis
{
    // 캐릭터 스탯 종류 열거형
    public enum CharacterStatType
    {
        MaxHealth = 0,               // 최대 체력
        MoveSpeed = 1,               // 이동 속도
        AttackPower = 2,             // 기본공격 공격력
        [Obsolete("Player defense is no longer part of the base stat set.")]
        Defense = 3,
        AttackSpeed = 4,             // 기본공격 공격 속도
        AttackRange = 5,             // 기본공격 사거리
        Magic = 6,                   // 스킬 데미지 증가율(%)
        SkillCooldownReduction = 7,  // 스킬 쿨타임 감소율(%)

        [Obsolete("Use AttackRange instead.")]
        Range = AttackRange,
        [Obsolete("Use SkillCooldownReduction instead.")]
        Cooldown = SkillCooldownReduction
    }

    // 모디파이어 적용 방식 (적용 순서: Flat → PercentAdd → PercentMultiply → 하한 → FlatAfterMinimum)
    public enum CharacterStatModifierMode
    {
        Flat,             // 고정값 덧셈 (예: +10)
        PercentAdd,       // 기본값 기준 퍼센트 합산 (예: +10%, +5% → 총 +15%)
        PercentMultiply,  // 최종값에 곱셈 (예: ×1.1)
        FlatAfterMinimum  // Fixed bonus granted after the stat floor and percentage modifiers.
    }

    // 스탯 기본값을 저장하는 구조체 (초기화 시 사용)
    [Serializable]
    public struct CharacterStatValue
    {
        public CharacterStatType statType; // 스탯 종류
        public float value;                // 기본값

        public CharacterStatValue(CharacterStatType statType, float value)
        {
            this.statType = statType;
            this.value = value;
        }
    }

    // 모디파이어 직렬화용 데이터 (인스펙터/아이템 설정에서 사용)
    [Serializable]
    public struct CharacterStatModifierData
    {
        public CharacterStatType statType; // 대상 스탯
        public float value;                // 수치
        public CharacterStatModifierMode mode; // 적용 방식

        public CharacterStatModifierData(CharacterStatType statType, float value, CharacterStatModifierMode mode)
        {
            this.statType = statType;
            this.value = value;
            this.mode = mode;
        }

        // 런타임 모디파이어로 변환 (source = 누가 적용했는지 추적용)
        public CharacterStatModifier ToModifier(object source)
        {
            return new CharacterStatModifier(statType, value, mode, source);
        }
    }

    // 런타임 모디파이어 (불변 구조체, source로 출처 추적 → 제거 시 사용)
    public readonly struct CharacterStatModifier
    {
        public CharacterStatType StatType { get; }  // 대상 스탯
        public float Value { get; }                  // 수치
        public CharacterStatModifierMode Mode { get; } // 적용 방식
        public object Source { get; }                // 출처 (아이템, 레벨업 등)
        public float MinimumFinalValue { get; }

        public CharacterStatModifier(
            CharacterStatType statType,
            float value,
            CharacterStatModifierMode mode = CharacterStatModifierMode.Flat,
            object source = null,
            float minimumFinalValue = 0f)
        {
            MinimumFinalValue = minimumFinalValue;
            StatType = statType;
            Value = value;
            Mode = mode;
            Source = source;
        }
    }

    // 스탯 변경 이벤트 인자 (어떤 스탯이 얼마에서 얼마로 바뀌었는지)
    public readonly struct CharacterStatChangedEventArgs
    {
        public CharacterStatType StatType { get; }  // 변경된 스탯
        public float PreviousValue { get; }          // 이전 값
        public float CurrentValue { get; }           // 현재 값

        public CharacterStatChangedEventArgs(CharacterStatType statType, float previousValue, float currentValue)
        {
            StatType = statType;
            PreviousValue = previousValue;
            CurrentValue = currentValue;
        }
    }

    // HP 변경 이벤트 인자 (현재HP, 최대HP의 이전/현재 값)
    public readonly struct CharacterHealthChangedEventArgs
    {
        public float PreviousValue { get; }      // 이전 HP
        public float CurrentValue { get; }       // 현재 HP
        public float PreviousMaxValue { get; }   // 이전 최대HP
        public float MaxValue { get; }           // 현재 최대HP
        public bool IsHealthCost { get; }
        public float NormalizedCurrent => MaxValue <= 0f ? 0f : CurrentValue / MaxValue; // 0~1 정규화 HP

        public CharacterHealthChangedEventArgs(float previousValue, float currentValue, float previousMaxValue, float maxValue, bool isHealthCost = false)
        {
            PreviousValue = previousValue;
            CurrentValue = currentValue;
            IsHealthCost = isHealthCost;
            PreviousMaxValue = previousMaxValue;
            MaxValue = maxValue;
        }
    }

    /// <summary>
    /// 공통 캐릭터 스탯 런타임 컨테이너.
    /// UI, 아이템, 레벨업 시스템은 이 컴포넌트만 구독/조작하면 된다.
    /// </summary>
    public class CharacterStats : MonoBehaviour
    {
        private const float HealthUnitEpsilon = 0.0001f;

        private readonly Dictionary<CharacterStatType, float> baseStatValues = new Dictionary<CharacterStatType, float>();   // 기본 스탯값
        private readonly Dictionary<CharacterStatType, float> finalStatValues = new Dictionary<CharacterStatType, float>(); // 모디파이어 적용 후 최종값
        private readonly List<CharacterStatModifier> modifiers = new List<CharacterStatModifier>(); // 활성 모디파이어 목록

        private float currentHealth; // 현재 HP (최대HP와 별도 관리)
        private readonly HealthDeltaAccumulator healthDeltas = new HealthDeltaAccumulator();

        // Sent before general HP listeners so a save from an HP callback includes the hit response.
        public event Action NonlethalDamageTaken;
        public event Action<CharacterStats, CharacterStatChangedEventArgs> StatChanged;   // 스탯 변경 이벤트
        public event Action<CharacterStats, CharacterHealthChangedEventArgs> HealthChanged; // HP 변경 이벤트

        private float maximumHealthLimit = float.PositiveInfinity;

        // Only the player installs a limit. Enemy and boss stat owners stay independent.
        public void SetMaximumHealthLimit(float limit)
        {
            if (limit == maximumHealthLimit) return;
            float oldHealth = currentHealth, oldMax = MaxHealth;
            maximumHealthLimit = limit;
            if (baseStatValues.TryGetValue(CharacterStatType.MaxHealth, out float hp))
                baseStatValues[CharacterStatType.MaxHealth] = Mathf.Min(hp, limit);
            RecalculateAllStats(clampHealthBeforeEvents: true);
            NotifyHealthChanged(oldHealth, oldMax, false);
        }

        public float ExcessMaximumHealth => Mathf.Max(0f, EvaluateStat(CharacterStatType.MaxHealth, ignoreLimit: true) - maximumHealthLimit);

        public float MaxHealth => ToHealthUnits(GetValue(CharacterStatType.MaxHealth));
        public float MoveSpeed => GetValue(CharacterStatType.MoveSpeed);
        public float AttackPower => GetValue(CharacterStatType.AttackPower);
        public float AttackSpeed => GetValue(CharacterStatType.AttackSpeed);
        public float AttackRange => GetValue(CharacterStatType.AttackRange);
        public float Magic => GetValue(CharacterStatType.Magic);
        public float SkillCooldownReduction => GetValue(CharacterStatType.SkillCooldownReduction);
        [Obsolete("Player defense is no longer part of the base stat set.")]
        public float Defense => 0f;
        [Obsolete("Use AttackRange instead.")]
        public float Range => AttackRange;
        [Obsolete("Use SkillCooldownReduction instead.")]
        public float Cooldown => SkillCooldownReduction;
        public float CurrentHealth => currentHealth;                                        // 현재 HP
        public float HealthNormalized => MaxHealth <= 0f ? 0f : currentHealth / MaxHealth; // HP 비율 (0~1)
        public bool IsDead => currentHealth <= 0f;                                         // 사망 여부

        // 기본 스탯을 설정하고 전체 재계산 (resetCurrentHealth=true면 HP를 최대로 초기화)
        public void ConfigureBaseStats(IEnumerable<CharacterStatValue> baseStats, bool resetCurrentHealth = true)
        {
            float previousCurrentHealth = currentHealth;
            float previousMaxHealth = MaxHealth;

            baseStatValues.Clear();
            if (baseStats != null)
            {
                foreach (CharacterStatValue stat in baseStats)
                {
                    baseStatValues[stat.statType] = stat.statType == CharacterStatType.MaxHealth ? Mathf.Min(stat.value, maximumHealthLimit) : stat.value;
                }
            }

            RecalculateAllStats();

            if (resetCurrentHealth)
            {
                currentHealth = MaxHealth;
            }
            else
            {
                currentHealth = ClampHealthUnits(currentHealth);
            }

            NotifyHealthChanged(previousCurrentHealth, previousMaxHealth, true);
        }

        public void ConfigureBaseStats(params CharacterStatValue[] baseStats)
        {
            ConfigureBaseStats((IEnumerable<CharacterStatValue>)baseStats, true);
        }

        // 특정 스탯의 기본값을 개별적으로 변경
        public void SetBaseStat(CharacterStatType statType, float value, bool restoreHealthToMax = false)
        {
            float previousCurrentHealth = currentHealth;
            float previousMaxHealth = MaxHealth;

            baseStatValues[statType] = statType == CharacterStatType.MaxHealth ? Mathf.Min(value, maximumHealthLimit) : value;
            RecalculateAllStats();

            if (statType == CharacterStatType.MaxHealth)
            {
                currentHealth = restoreHealthToMax ? MaxHealth : ClampHealthUnits(currentHealth);
                NotifyHealthChanged(previousCurrentHealth, previousMaxHealth, true);
            }
        }

        // 모디파이어 적용 전 기본값 반환
        public float GetBaseValue(CharacterStatType statType)
        {
            return baseStatValues.TryGetValue(statType, out float value) ? value : 0f;
        }

        // 모디파이어 적용 후 최종값 반환
        public float GetValue(CharacterStatType statType)
        {
            return finalStatValues.TryGetValue(statType, out float value) ? value : 0f;
        }

        public bool TryGetValue(CharacterStatType statType, out float value)
        {
            return finalStatValues.TryGetValue(statType, out value);
        }

        // 현재 최종 스탯값의 스냅샷 생성 (저장/비교용)
        public CharacterStatValue[] CreateSnapshot()
        {
            CharacterStatValue[] snapshot = new CharacterStatValue[finalStatValues.Count];
            int index = 0;
            foreach (KeyValuePair<CharacterStatType, float> pair in finalStatValues)
            {
                snapshot[index++] = new CharacterStatValue(pair.Key, pair.Value);
            }
            return snapshot;
        }

        // Floating point addition and multiplication are not associative. Keep the
        // numeric fold canonical without sorting inventory, changing source identity,
        // or allocating scratch arrays on each combat stat query.
        private sealed class ModifierOrder : IComparer<CharacterStatModifier>
        {
            internal static readonly ModifierOrder Instance = new ModifierOrder();
            public int Compare(CharacterStatModifier a, CharacterStatModifier b)
            {
                int type = ((int)a.StatType).CompareTo((int)b.StatType);
                if (type != 0) return type;
                int mode = ((int)a.Mode).CompareTo((int)b.Mode);
                return mode != 0 ? mode : a.Value.CompareTo(b.Value);
            }
        }

        private void InsertModifier(CharacterStatModifier modifier)
        {
            int index = modifiers.BinarySearch(modifier, ModifierOrder.Instance);
            modifiers.Insert(index < 0 ? ~index : index, modifier);
        }

        // 모디파이어 추가 → 전체 재계산 → HP 클램핑
        public void AddModifier(CharacterStatModifier modifier)
        {
            float previousCurrentHealth = currentHealth;
            float previousMaxHealth = MaxHealth;

            InsertModifier(modifier);
            RecalculateAllStats();
            ClampHealthAfterStatRefresh(previousCurrentHealth, previousMaxHealth);
        }

        public void AddModifier(
            CharacterStatType statType,
            float value,
            CharacterStatModifierMode mode = CharacterStatModifierMode.Flat,
            object source = null)
        {
            AddModifier(new CharacterStatModifier(statType, value, mode, source));
        }

        // Commit a linked pair before notifying health or stat listeners.
        public void AddModifierPair(CharacterStatModifier first, CharacterStatModifier second)
        {
            float previousHealth = currentHealth;
            float previousMax = MaxHealth;
            InsertModifier(first);
            InsertModifier(second);
            RecalculateAllStats(clampHealthBeforeEvents: true);
            NotifyHealthChanged(previousHealth, previousMax, false);
        }

        // Replace one source's contribution to a single stat in one recalculation.
        // Subscribers must never observe an unmodified speed between two slow strengths.
        public void SetSourceModifier(CharacterStatType type, float value, CharacterStatModifierMode mode, object source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            var oldHealth = currentHealth;
            var oldMax = MaxHealth;
            bool changed = false;
            for (int i = modifiers.Count - 1; i >= 0; i--)
            {
                if (modifiers[i].StatType != type || !Equals(modifiers[i].Source, source)) continue;
                modifiers.RemoveAt(i);
                changed = true;
            }
            if (value != 0f) InsertModifier(new CharacterStatModifier(type, value, mode, source));
            else if (!changed) return;
            RecalculateAllStats();
            ClampHealthAfterStatRefresh(oldHealth, oldMax);
        }

        // 특정 출처(아이템/버프)의 모든 모디파이어 제거
        public int RemoveModifiersFromSource(object source)
        {
            if (source == null)
            {
                return 0;
            }

            float previousCurrentHealth = currentHealth;
            float previousMaxHealth = MaxHealth;

            int removedCount = 0;
            for (int i = modifiers.Count - 1; i >= 0; i--)
            {
                if (!Equals(modifiers[i].Source, source))
                {
                    continue;
                }

                modifiers.RemoveAt(i);
                removedCount++;
            }
            if (removedCount <= 0)
            {
                return 0;
            }

            RecalculateAllStats();
            ClampHealthAfterStatRefresh(previousCurrentHealth, previousMaxHealth);
            return removedCount;
        }

        // 모든 모디파이어 초기화 (레벨업 리셋 등)
        public void ClearModifiers()
        {
            if (modifiers.Count == 0)
            {
                return;
            }

            float previousCurrentHealth = currentHealth;
            float previousMaxHealth = MaxHealth;

            modifiers.Clear();
            RecalculateAllStats();
            ClampHealthAfterStatRefresh(previousCurrentHealth, previousMaxHealth);
        }

        // 데미지 적용 (HP 감소, 실제 받은 데미지 반환)
        public float ApplyDamage(float damage)
        {
            return ApplyDamage(damage, HealthEffectSource.Legacy);
        }

        public float ApplyDamage(float damage, HealthEffectSource source)
        {
            if (damage <= 0f || MaxHealth <= 0f || IsDead) return 0f;
            HealthDeltaPreview preview = PreviewDamage(damage, source);
            return TryApplyDamage(preview, out float applied) ? applied : 0f;
        }

        public HealthDeltaPreview PreviewDamage(float damage, HealthEffectSource source)
            => healthDeltas.PreviewDamage(damage, source);

        public HealthDeltaPreview PreviewPreciseDamage(double damage, HealthEffectSource source)
            => healthDeltas.PreviewPreciseDamage(damage, source);

        // A revival replaces the lethal outcome without publishing an intermediate HP-zero event.
        public bool TryApplyDamage(HealthDeltaPreview preview, out float applied, float? revivalHealth = null, bool isHealthCost = false,
            Action onRevivalCommitted = null)
        {
            if (!TryCommitDamage(preview, out applied, out float previous, revivalHealth)) return false;
            if (revivalHealth.HasValue) onRevivalCommitted?.Invoke();
            PublishDamageChange(previous, isHealthCost, revivalHealth.HasValue);
            return true;
        }

        // Enemy hits commit their on-hit state after the HP ledger accepts the hit and before HP listeners run.
        public bool TryApplyDamageWithEffect<T>(HealthDeltaPreview preview, out float applied, T effect)
            where T : struct, IAcceptedDamageEffect
        {
            if (!TryCommitDamage(preview, out applied, out float previous)) return false;
            effect.OnDamageCommitted();
            PublishDamageChange(previous);
            return true;
        }

        private bool TryCommitDamage(HealthDeltaPreview preview, out float applied, out float previousCurrentHealth, float? revivalHealth = null)
        {
            previousCurrentHealth = ToHealthUnits(currentHealth);
            applied = 0f;
            if (preview.Healing || IsDead || MaxHealth <= 0f) return false;
            if (revivalHealth.HasValue && (float.IsNaN(revivalHealth.Value) || float.IsInfinity(revivalHealth.Value)
                || revivalHealth.Value <= 0f)) throw new ArgumentOutOfRangeException(nameof(revivalHealth));
            if (!healthDeltas.TryCommit(preview)) return false;
            if (revivalHealth.HasValue)
            {
                healthDeltas.BeginLifetime();
                currentHealth = Mathf.Clamp(ToHealthUnits(revivalHealth.Value), Mathf.Min(1f, MaxHealth), MaxHealth);
            }
            else currentHealth = Mathf.Max(0f, previousCurrentHealth - preview.WholeUnits);
            applied = Mathf.Max(0f, previousCurrentHealth - currentHealth);
            return true;
        }

        private void PublishDamageChange(float previous, bool isHealthCost = false, bool revived = false)
        {
            if (!isHealthCost && !revived && currentHealth > 0 && currentHealth < previous)
                NonlethalDamageTaken?.Invoke();
            NotifyHealthChanged(previous, MaxHealth, false, isHealthCost);
        }

        // HP 회복 (최대HP 초과 불가, 실제 회복량 반환)
        public float RestoreHealth(float amount)
        {
            return RestoreHealth(amount, HealthEffectSource.Legacy);
        }

        public float RestoreHealth(float amount, HealthEffectSource source)
        {
            float previousHealth = currentHealth;
            float applied = ApplyHealing(amount, source);
            if (applied > 0f) NotifyHealthChanged(previousHealth, MaxHealth, false);
            return applied;
        }

        public float GrantMaxHealthAndHeal(float gain, object modifierSource, HealthEffectSource healingSource)
        {
            if (gain <= 0f || IsDead) return 0f;
            float previousHealth = currentHealth, previousMaximum = MaxHealth;
            InsertModifier(new CharacterStatModifier(CharacterStatType.MaxHealth, gain, CharacterStatModifierMode.FlatAfterMinimum, modifierSource));
            var changes = CalculateStatChanges();
            float applied = ApplyHealing(Mathf.Max(0f, MaxHealth - previousMaximum), healingSource);
            PublishStatChanges(changes);
            NotifyHealthChanged(previousHealth, previousMaximum, false);
            return applied;
        }

        private float ApplyHealing(float amount, HealthEffectSource source)
        {
            if (amount <= 0f || MaxHealth <= 0f)
            {
                return 0f;
            }

            if (currentHealth >= MaxHealth)
            {
                healthDeltas.ClearHealing();
                return 0f;
            }
            HealthDeltaPreview preview = healthDeltas.PreviewHealing(amount, source);
            if (!healthDeltas.TryCommit(preview)) return 0f;
            float previousCurrentHealth = ToHealthUnits(currentHealth);
            currentHealth = Mathf.Min(MaxHealth, previousCurrentHealth + preview.WholeUnits);
            return Mathf.Max(0f, currentHealth - previousCurrentHealth);
        }

        public sealed class RuntimeSnapshot
        {
            internal readonly CharacterStatValue[] Bases;
            internal readonly CharacterStatModifier[] Modifiers;
            public readonly float Health;
            public readonly HealthDeltaAccumulator Ledger;
            internal RuntimeSnapshot(CharacterStatValue[] bases, CharacterStatModifier[] modifiers,
                float health, HealthDeltaAccumulator ledger)
            { Bases=bases; Modifiers=modifiers; Health=health; Ledger=ledger; }
        }

        public RuntimeSnapshot CaptureRuntime(Func<object,bool> includeModifier)
        {
            var bases=new List<CharacterStatValue>(baseStatValues.Count);
            foreach(var pair in baseStatValues) bases.Add(new CharacterStatValue(pair.Key,pair.Value));
            var retained=new List<CharacterStatModifier>();
            foreach(var modifier in modifiers)
                if(includeModifier==null || includeModifier(modifier.Source))retained.Add(modifier);
            return new RuntimeSnapshot(bases.ToArray(),retained.ToArray(),currentHealth,healthDeltas.CloneRuntime());
        }

        public void RestoreRuntime(RuntimeSnapshot snapshot, Func<bool> stillCurrent = null)
        {
            if(snapshot==null)throw new ArgumentNullException(nameof(snapshot));
            baseStatValues.Clear();foreach(var value in snapshot.Bases)baseStatValues[value.statType]=value.value;
            modifiers.Clear();modifiers.AddRange(snapshot.Modifiers);
            RecalculateAllStats();
            if(stillCurrent!=null&&!stillCurrent())return;
            SetCurrentHealth(snapshot.Health);
            if(stillCurrent!=null&&!stillCurrent())return;
            healthDeltas.RestoreRuntime(snapshot.Ledger);
        }

        public HealthDeltaAccumulator RuntimeHealthLedger => healthDeltas;
        public void BeginHealthLifetime() => healthDeltas.BeginLifetime();
        public void RemoveHealthEffectSource(HealthEffectSource source) => healthDeltas.RemoveSource(source);
        public float DamageRemainder(HealthEffectSource source) => healthDeltas.DamageRemainder(source);
        public float HealingRemainder(HealthEffectSource source) => healthDeltas.HealingRemainder(source);
        public List<HealthDeltaRemainderData> CapturePersistentHealthDeltas() => healthDeltas.CapturePersistent();
        public void RestorePersistentHealthDeltas(IEnumerable<HealthDeltaRemainderData> entries,
            Func<string, HealthEffectSource?> resolve)
        {
            healthDeltas.RestorePersistent(entries, resolve);
            if (currentHealth >= MaxHealth) healthDeltas.ClearHealing();
        }

        // An explicit state correction, such as a boss phase transition, is not a heal effect.
        public void AdjustCurrentHealth(float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value)) throw new ArgumentOutOfRangeException(nameof(value));
            float previousCurrentHealth = currentHealth;
            currentHealth = ClampHealthUnits(value);
            NotifyHealthChanged(previousCurrentHealth, MaxHealth, false);
        }

        // HP를 최대로 완전 회복
        public void ResetHealthToMax()
        {
            float previousCurrentHealth = currentHealth;
            currentHealth = MaxHealth;
            NotifyHealthChanged(previousCurrentHealth, MaxHealth, true);
        }

        public void SetCurrentHealth(float value)
        {
            float previousCurrentHealth = currentHealth;
            float minimumAliveHealth = MaxHealth > 0f ? Mathf.Min(1f, MaxHealth) : 0f;
            currentHealth = Mathf.Clamp(ToHealthUnits(value), minimumAliveHealth, MaxHealth);
            NotifyHealthChanged(previousCurrentHealth, MaxHealth, true);
        }

        // 스탯 재계산 후 HP가 최대HP를 초과하지 않도록 클램핑
        private void ClampHealthAfterStatRefresh(float previousCurrentHealth, float previousMaxHealth)
        {
            currentHealth = ClampHealthUnits(currentHealth);
            NotifyHealthChanged(previousCurrentHealth, previousMaxHealth, false);
        }

        private float ClampHealthUnits(float value)
        {
            return Mathf.Clamp(ToHealthUnits(value), 0f, MaxHealth);
        }

        public static float ToHealthUnits(float value)
        {
            if (value <= 0f)
            {
                return 0f;
            }

            return Mathf.Floor(value + 0.5f + HealthUnitEpsilon);
        }

        public static float ToHealthDeltaUnits(float value)
        {
            if (value <= 0f)
            {
                return 0f;
            }

            return Mathf.Floor(value + 0.0000001f);
        }

        // HP 변경 이벤트 발행 (force=true면 값 변화 없어도 강제 발행)
        private void NotifyHealthChanged(float previousCurrentHealth, float previousMaxHealth, bool force, bool isHealthCost = false)
        {
            float currentMaxHealth = MaxHealth;
            if (currentHealth >= currentMaxHealth) healthDeltas.ClearHealing();
            if (!force
                && Mathf.Approximately(previousCurrentHealth, currentHealth)
                && Mathf.Approximately(previousMaxHealth, currentMaxHealth))
            {
                return;
            }

            healthDeltas.InvalidatePreviews();
            if (growthNotifications != null) return;
            HealthChanged?.Invoke(
                this,
                new CharacterHealthChangedEventArgs(previousCurrentHealth, currentHealth, previousMaxHealth, currentMaxHealth, isHealthCost));
        }

        // 모든 스탯을 기본값 + 모디파이어로 재계산하고, 변경된 스탯에 대해 이벤트 발행
        private void RecalculateAllStats(bool clampHealthBeforeEvents = false)
        {
            var changes = CalculateStatChanges();
            if (clampHealthBeforeEvents) currentHealth = ClampHealthUnits(currentHealth);
            PublishStatChanges(changes);
        }

        private List<CharacterStatChangedEventArgs> CalculateStatChanges()
        {
            // Complete the operation's values before publishing synchronous callbacks.
            // Locals also keep nested modifier changes from mutating this event iteration.
            var previous = new Dictionary<CharacterStatType, float>(finalStatValues);
            var types = new HashSet<CharacterStatType>();
            foreach (var pair in baseStatValues) types.Add(pair.Key);
            for (int i=0;i<modifiers.Count;i++) types.Add(modifiers[i].StatType);
            var changes = new List<CharacterStatChangedEventArgs>();
            finalStatValues.Clear();
            foreach (var type in types)
            {
                float current=EvaluateStat(type);
                finalStatValues[type]=current;
                float before=previous.TryGetValue(type,out float cached)?cached:0f;
                if(!Mathf.Approximately(before,current)) changes.Add(new CharacterStatChangedEventArgs(type,before,current));
            }
            foreach(var pair in previous)
                if(!finalStatValues.ContainsKey(pair.Key) && !Mathf.Approximately(pair.Value,0f))
                    changes.Add(new CharacterStatChangedEventArgs(pair.Key,pair.Value,0f));
            return changes;
        }

        private List<CharacterStatChangedEventArgs> growthNotifications;

        // A save triggered by a stat/HP listener sees the selected outcome, the granted values
        // and any accompanying HP heal after the same choice has been consumed.
        public void CommitGrowthChoice(Action resolve)
        {
            if (growthNotifications != null) { resolve(); return; }
            float oldHealth = currentHealth, oldMaximum = MaxHealth;
            var changes = new List<CharacterStatChangedEventArgs>();
            growthNotifications = changes;
            try { resolve(); }
            finally
            {
                growthNotifications = null;
                PublishStatChanges(changes);
                NotifyHealthChanged(oldHealth, oldMaximum, false);
            }
        }

        private void PublishStatChanges(List<CharacterStatChangedEventArgs> changes)
        {
            if (growthNotifications != null) { growthNotifications.AddRange(changes); return; }
            foreach (var change in changes) StatChanged?.Invoke(this, change);
        }

        // 단일 스탯의 최종값 계산: 기본값 → Flat 합산 → PercentAdd 합산 → PercentMultiply 곱셈
        private float EvaluateStat(CharacterStatType statType, bool ignoreLimit = false)
        {
            float minimumFinalValue = 0f;
            float afterMinimum = 0f;
            float value = GetBaseValue(statType);    // 1단계: 기본값
            float additivePercent = 0f;              // PercentAdd 합계 (여러 개가 합산됨)
            float multiplicativePercent = 1f;        // PercentMultiply 누적곱

            for (int i = 0; i < modifiers.Count; i++)
            {
                CharacterStatModifier modifier = modifiers[i];
                if (modifier.StatType != statType)
                {
                    continue;
                }

                minimumFinalValue = Mathf.Max(minimumFinalValue, modifier.MinimumFinalValue);
                switch (modifier.Mode)
                {
                    case CharacterStatModifierMode.FlatAfterMinimum:
                        afterMinimum += modifier.Value;
                        break;
                    case CharacterStatModifierMode.Flat:          // 2단계: 고정값 합산
                        value += modifier.Value;
                        break;
                    case CharacterStatModifierMode.PercentAdd:    // 3단계: 퍼센트 합산 (나중에 한번에 적용)
                        additivePercent += modifier.Value;
                        break;
                    case CharacterStatModifierMode.PercentMultiply: // 4단계: 곱셈 누적 (나중에 한번에 적용)
                        multiplicativePercent *= 1f + modifier.Value;
                        break;
                }
            }

            value *= 1f + additivePercent;    // PercentAdd 적용 (예: 기본100, +10% → 110)
            value *= multiplicativePercent;  // PercentMultiply 적용 (예: 110 × 1.2 → 132)
            float floored = Mathf.Max(minimumFinalValue, value);
            float total = Mathf.Max(minimumFinalValue, floored + afterMinimum);
            return statType == CharacterStatType.MaxHealth && !ignoreLimit ? Mathf.Min(maximumHealthLimit, total) : total;
        }
    }
}
