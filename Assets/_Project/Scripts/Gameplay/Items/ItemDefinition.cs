using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace Necrocis
{
    public enum ItemDescriptionMode { Legacy = 0, Auto = 1, Custom = 2 }

    public sealed class ItemDefinition
    {
        public string ItemId { get; }
        public string DisplayName { get; }
        public string LegacyDescription { get; }
        public PlayerItemCategory Category { get; }
        public ItemDefinition(string id, string name, string description, PlayerItemCategory category)
        { ItemId = id; DisplayName = name; LegacyDescription = description; Category = category; }
    }

    public static class ItemDefinitions
    {
        private static readonly ReadOnlyCollection<ItemDefinition> definitions = Array.AsReadOnly(new[]
        {
            new ItemDefinition("double_core", "이중핵", "발사체 2개 발사 (각 70% 피해, 삼중핵과 함께 보유 시 4발·각 50%)", PlayerItemCategory.BasicProjectile),
            new ItemDefinition("triple_core", "삼중핵", "발사체 3개 발사 (각 50% 피해, 이중핵과 함께 보유 시 4발)", PlayerItemCategory.BasicProjectile),
            new ItemDefinition("homing_cell", "유도 세포", "적을 추적하는 유도 투사체 (광선은 전방 45도 안의 가까운 적을 조준)", PlayerItemCategory.BasicProjectile),
            new ItemDefinition("hypertrophy_cell", "비대 세포", "투사체 크기·충돌 범위 45%, 사거리 25% 증가 (광선 폭·사거리에도 적용)", PlayerItemCategory.BasicProjectile),
            new ItemDefinition("reflux_organ", "역류 장기", "왕복 경로마다 최대 3명 타격, 복귀 피해 60% (광선 사용 시 피해 +20%)", PlayerItemCategory.BasicProjectile),
            new ItemDefinition("piercing_mucus", "관통 점액", "최대 3명 관통, 관통마다 피해 25% 감소 (광선 사용 시 피해 +20%)", PlayerItemCategory.BasicProjectile),
            new ItemDefinition("laryngeal_nerve", "후두 신경", "뒤쪽으로 75% 피해의 추가 투사체 발사", PlayerItemCategory.BasicProjectile),
            new ItemDefinition("beam_organ", "광선 기관", "80% 피해의 관통 광선 공격 (다중핵·후방·증식·분열·폭발 적용, 궤도 효과는 광선 보너스로 전환)", PlayerItemCategory.BasicProjectile),
            new ItemDefinition("split_tissue", "분열 조직", "적 명중 시 양옆으로 각각 35% 피해의 추가 투사체 생성 (추가 분열 없음)", PlayerItemCategory.BasicProjectile),
            new ItemDefinition("explosive_blood_cell", "폭발 혈구", "원거리 직접 피해 70%, 주변 적에게 같은 피해의 폭발 공격", PlayerItemCategory.BasicProjectile),
            new ItemDefinition("acidic_rupture", "산성 파열", "적중 위치에 4초간 초당 0.5 피해의 산성 장판 생성 (최대 2개, 근처 장판은 지속 갱신)", PlayerItemCategory.BasicProjectile),
            new ItemDefinition("cell_proliferation", "세포 증식", "공격마다 25% 확률로 0.5초 후 70% 피해의 추가 공격", PlayerItemCategory.BasicProjectile),
            new ItemDefinition("pulse_bullet", "맥동 탄환", "투사체가 이동하며 크기와 충돌 범위가 변화 (광선 사용 시 폭 +20%)", PlayerItemCategory.BasicProjectile),
            new ItemDefinition("vascular_reflection", "혈관 반사", "벽에 튕기는 반사 투사체 (광선 사용 시 피해 +15%)", PlayerItemCategory.BasicProjectile),
            new ItemDefinition("toxic_mucosa", "독성 점막", "적중 시 4초간 1초마다 적중 피해의 15% 중독 피해 (지속 갱신, 강한 중독 유지)", PlayerItemCategory.BasicProjectile),
            new ItemDefinition("freezing_nerve", "빙결 신경", "공격 적중 시 2초간 적 이동속도 30% 감소", PlayerItemCategory.BasicProjectile),
            new ItemDefinition("hemorrhage_organ", "출혈 기관", "적중 시 3.2초간 0.8초마다 적중 피해의 15% 출혈 피해 (지속 갱신, 강한 출혈 유지)", PlayerItemCategory.BasicProjectile),
            new ItemDefinition("overheated_organ", "과열 기관", "연속 공격마다 공격속도 +6% (10중첩 시 주변 150% 피해 후 중첩 초기화, 자해 없음)", PlayerItemCategory.BasicProjectile),
            new ItemDefinition("mutant_eye", "돌연변이 안구", "발사 방향이 좌우 20도 내에서 무작위 변화, 기본 공격 피해 +2.5", PlayerItemCategory.BasicProjectile),
            new ItemDefinition("organ_tentacle", "장기 촉수", "주변 적 최대 2명을 1.2초마다 공격력의 30% 피해로 자동 공격", PlayerItemCategory.BasicProjectile),
            new ItemDefinition("rampage_bloodflow", "폭주 혈류", "이동 6초마다 기본 공격 피해 +0.75 (최대 +2.25), 정지 시 4초마다 감소", PlayerItemCategory.BasicProjectile),
            new ItemDefinition("muscle_spasm", "근육 경련", "근접 공격 범위 1.7배, 근접 공격속도 20% 감소 (원거리 공속 유지)", PlayerItemCategory.BasicProjectile),
            new ItemDefinition("unstable_core", "불안정 핵", "5초마다 기본 공격 피해가 90~150% 사이에서 변경", PlayerItemCategory.BasicProjectile),
            new ItemDefinition("bio_resonance", "생체 공명", "3초 내 같은 적 연속 공격 시 피해 +10% (최대 +30%)", PlayerItemCategory.BasicProjectile),
            new ItemDefinition("blood_pressure_burst", "혈압 폭발", "잃은 체력 10%당 공격속도 +6% (최대 +54%)", PlayerItemCategory.BasicProjectile),
            new ItemDefinition("void_cell", "공허 세포", "공격 시 20% 확률로 적 주변에서 70% 피해의 추가 탄환 생성", PlayerItemCategory.BasicProjectile),
            new ItemDefinition("forbidden_growth", "금단 성장", "최대 체력 -2, 공격력 +3", PlayerItemCategory.BasicProjectile),
            new ItemDefinition("overclock_nerve", "과속 신경", "최대 체력 -2, 이동속도 +2 증가", PlayerItemCategory.BasicProjectile),
            new ItemDefinition("blood_contract", "피의 계약", "적 20명 처치마다 최대 체력 +1 및 회복 (최대 +4), 완료 전 받는 피해 1.25배·80킬 완료 시 페널티 해제", PlayerItemCategory.BasicProjectile),
            new ItemDefinition("hyperplasia_heart", "과증식 심장", "잃은 체력에 비례해 기본 공격 피해 증가 (최대 +3)", PlayerItemCategory.BasicProjectile),
            new ItemDefinition("decay_organ", "부패 장기", "전투 시간 90초마다 기본 공격 피해 +0.5 (최대 +3)", PlayerItemCategory.BasicProjectile),
            new ItemDefinition("rupture_muscle", "파열 근육", "공격 2회마다 기본 공격 피해 +1·이동속도 -0.15 (최대 3중첩)", PlayerItemCategory.BasicProjectile),
            new ItemDefinition("imperfect_regeneration", "불완전 재생", "최대 체력 -2, 피격 2초 후 체력 +1 회복 (15초 쿨타임)", PlayerItemCategory.BasicProjectile),
            new ItemDefinition("severance_reflex", "절단 반사", "피격 후 5초간 기본 공격 피해 +3", PlayerItemCategory.BasicProjectile),
            new ItemDefinition("bio_gamble", "생체 도박", "기본 성장량 보장, 30% 확률로 성장량 2배", PlayerItemCategory.BasicProjectile),
            new ItemDefinition("exoskeleton", "외골격", "받는 피해 25% 감소, 대신 이동속도 -1.5", PlayerItemCategory.BasicProjectile),
            new ItemDefinition("platelet_membrane", "혈소판 막", "피해 1을 흡수하는 보호막 (소진 후 20초에 재생성)", PlayerItemCategory.BasicProjectile),
            new ItemDefinition("recovery_factor", "회복 인자", "전투 시간 45초마다 체력 +1 회복", PlayerItemCategory.BasicProjectile),
            new ItemDefinition("reflective_skin", "반사 피부", "피격 시 실제 받은 피해의 75% 반사", PlayerItemCategory.BasicProjectile),
            new ItemDefinition("bio_barrier", "생체 장막", "정지 0.5초마다 받는 피해 10% 감소 (최대 30%)", PlayerItemCategory.BasicProjectile),
            new ItemDefinition("split_regeneration", "분열 재생", "한 런에 한 번, 체력이 0이 되기 직전 체력 4로 부활하고 1.5초 무적", PlayerItemCategory.BasicProjectile),
            new ItemDefinition("infected_host", "감염 숙주", "잡몹 처치 시 15% 확률로 6초간 30% 피해의 아군 생성 (최대 2명)", PlayerItemCategory.BasicProjectile),
            new ItemDefinition("spore_colony", "포자 군집", "일정 시간마다 적에게 달려드는 작은 포자 생명체 소환", PlayerItemCategory.BasicProjectile),
            new ItemDefinition("blood_drone", "혈액 드론", "1초마다 드론 반경 9 안의 적에게 유도 혈탄 발사 (공격력의 25% 피해, 가까운 일반 적 우선)", PlayerItemCategory.BasicProjectile),
            new ItemDefinition("guardian_organ", "수호 장기", "플레이어 주변을 맴돌며 4초마다 적 투사체 하나 방어", PlayerItemCategory.BasicProjectile),
            new ItemDefinition("tentacle_colony", "촉수 군체", "3초마다 적 2명에게 1.2초간 50% 둔화와 10% 피해", PlayerItemCategory.BasicProjectile),
            new ItemDefinition("electric_neural_network", "전기 신경망", "적 처치 시 최대 3명에게 공격력 40%의 연쇄 전류 (최소 피해 1, 5초 쿨타임)", PlayerItemCategory.BasicProjectile),
            new ItemDefinition("infection_transference", "감염 전이", "적 처치 시 주변 3명에게 3초간 초당 공격력 15% 감염 피해 (최소 0.5, 5초 쿨타임)", PlayerItemCategory.BasicProjectile),
            new ItemDefinition("macrophage", "대식 세포", "적 처치 시 5초간 공격력 +0.75 (최대 3중첩)", PlayerItemCategory.BasicProjectile),
            new ItemDefinition("gluttonous_organ", "폭식 장기", "적 처치 시 3초 동안 이동속도 증가 (최대 4스택)", PlayerItemCategory.BasicProjectile),
            new ItemDefinition("heart_sniper", "심장 저격", "체력 60% 이상인 적에게 직접 공격 피해 25% 증가", PlayerItemCategory.BasicProjectile),
            new ItemDefinition("bloodflow_acceleration", "혈류 가속", "보스·엘리트 근처에서 공격속도 25% 증가", PlayerItemCategory.BasicProjectile),
            new ItemDefinition("focused_nerve", "집중 신경", "주변 적 1명 이하일 때 기본 공격 피해 +2.5, 2~3명일 때 +1.25", PlayerItemCategory.BasicProjectile),
            new ItemDefinition("execution_instinct", "처형 본능", "체력 30% 미만 적을 35% 확률로 처형 (보스·엘리트는 추가 피해 100%)", PlayerItemCategory.BasicProjectile),
            new ItemDefinition("berserk_cell", "광폭 세포", "보스전 진입 시 15초간 공격력 +0.5, 이동속도 +0.5, 공격속도 +25%", PlayerItemCategory.BasicProjectile),
            new ItemDefinition("unstable_cell", "불안정 세포", "투사체 속도 50~150%, 느린 탄 30%는 피해 130% (광선도 30% 확률로 피해 130%)", PlayerItemCategory.BasicProjectile),
            new ItemDefinition("grotesque_growth", "기괴 성장", "10초마다 소형화·이동속도 +1 또는 대형화·공격력 +2·이동속도 -0.25", PlayerItemCategory.BasicProjectile),
            new ItemDefinition("mutation_rampage", "돌연변이 폭주", "15초마다 10초간 공격력 +2·이동속도 +1.5·공격속도 +30% 중 하나 (약화 없음)", PlayerItemCategory.BasicProjectile),
            new ItemDefinition("parasitic_bomb", "기생 폭탄", "적 처치 시 20% 확률로 처치한 적 위치에 반경 4·공격력 100% 폭발", PlayerItemCategory.BasicProjectile),
            new ItemDefinition("frenzy_hormone", "광란 호르몬", "피격 시 공격력 +2·이동속도 +1.5·공격속도 +30% 중 하나 (5초 지속, 8초 쿨타임)", PlayerItemCategory.BasicProjectile),
        });
        private static readonly Dictionary<string, ItemDefinition> byId = BuildIndex();
        public static IReadOnlyList<ItemDefinition> All => new List<ItemDefinition>(byId.Values);
        public static bool TryGet(string id, out ItemDefinition definition)
        {
            definition = null;
            return id != null && byId.TryGetValue(id, out definition);
        }
        private static Dictionary<string, ItemDefinition> BuildIndex()
        {
            var result = new Dictionary<string, ItemDefinition>(StringComparer.OrdinalIgnoreCase);
            foreach (var definition in definitions) result.Add(definition.ItemId, definition);
            foreach (var item in PlayerStatItemCatalog.Items) result.Add(item.Id, new ItemDefinition(item.Id, item.Name, item.Description,
                item.Stat == CharacterStatType.MaxHealth ? PlayerItemCategory.SurvivalDefense : PlayerItemCategory.AttackStyle));
            return result;
        }
    }
}
