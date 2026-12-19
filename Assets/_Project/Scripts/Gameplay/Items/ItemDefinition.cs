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
        public string CardDescription { get; }
        public ItemDefinition(string id, string name, string description, PlayerItemCategory category, string cardDescription = null)
        {
            ItemId = id;
            DisplayName = name;
            LegacyDescription = description;
            Category = category;
            CardDescription = cardDescription ?? description;
        }
    }

    public static class ItemDefinitions
    {
        private static readonly ReadOnlyCollection<ItemDefinition> definitions = Array.AsReadOnly(new[]
        {
            new ItemDefinition("double_core", "이중핵", "발사체 2개 발사 (각 70% 피해, 삼중핵과 함께 보유 시 4발·각 50%)", PlayerItemCategory.BasicProjectile,
                cardDescription: "탄 2발 발사 · 각 70% 피해"),
            new ItemDefinition("triple_core", "삼중핵", "발사체 3개 발사 (각 50% 피해, 이중핵과 함께 보유 시 4발)", PlayerItemCategory.BasicProjectile,
                cardDescription: "탄 3발 발사 · 각 50% 피해"),
            new ItemDefinition("homing_cell", "유도 세포", "발사 시 유도를 가진 원탄은 8m 안에서 벽에 가리지 않은 가장 가까운 적을 추적한다. 관통으로 이미 맞힌 적은 건너뛴다. 광선은 사거리 안에서 전방 좌우 45° 이내의 적을 조준한다.", PlayerItemCategory.BasicProjectile,
                cardDescription: "탄이 적을 따라감"),
            new ItemDefinition("hypertrophy_cell", "비대 세포", "투사체 크기와 수평 명중 반경 +45%, 사거리 +25%. 왕복탄의 전환 거리와 광선 폭·사거리에도 적용된다. 분열탄은 부모의 크기와 사거리 기준을 이어받고, 증식 광선은 예약 당시의 폭·사거리를 사용한다.", PlayerItemCategory.BasicProjectile,
                cardDescription: "투사체 크기 +45%\n사거리 +25%"),
            new ItemDefinition("reflux_organ", "역류 장기", "탄이 왕복하며 편도당 최대 3명을 타격한다. 복귀 중 처음 맞는 적은 100%, 갈 때 맞힌 적은 60% 피해를 받는다. 광선 사용 시 피해 +20%.", PlayerItemCategory.BasicProjectile,
                cardDescription: "왕복 · 편도당 최대 3명\n복귀 재적중 피해 60%"),
            new ItemDefinition("laryngeal_nerve", "후두 신경", "W 공격 시 시선 반대로 1발을 추가 발사한다. 후방 피해는 다중탄 분산 전 기본탄 또는 광선 한 줄 피해의 75%. 유도 광선에서는 정면 광선 중앙축의 반대로 발사한다.", PlayerItemCategory.BasicProjectile,
                cardDescription: "뒤로 1발 추가 발사\n피해 75%"),
            new ItemDefinition("explosive_blood_cell", "폭발 혈구", "W 직격 피해가 70%가 된다. 직격한 적마다 반경 2m에서 주변 적에게 같은 기준 피해를 준다. 직접 맞은 적은 자기 폭발 피해를 받지 않는다.", PlayerItemCategory.BasicProjectile,
                cardDescription: "직격 피해 70%\n주변 2m에 같은 피해"),
            new ItemDefinition("cell_proliferation", "세포 증식", "일반 W는 발사 묶음마다, 유지형 광선은 피해 주기마다 시작할 때 25% 확률로 한 번 추첨한다. 성공하면 0.5초 뒤 원래 기준 피해의 70%로 한 번 더 공격한다. 추가 공격은 다시 증식하지 않는다.", PlayerItemCategory.BasicProjectile,
                cardDescription: "W 25% 확률로 증식\n0.5초 뒤 70% 피해"),
            new ItemDefinition("pulse_bullet", "맥동 탄환", "투사체가 이동하며 크기와 충돌 범위가 변화 (광선 사용 시 폭 +20%)", PlayerItemCategory.BasicProjectile,
                cardDescription: "비행 중 탄 크기 변화"),
            new ItemDefinition("overheated_organ", "과열 기관", "1.4초 안에 Q·W 기본 공격을 이어가면 공격속도가 중첩당 6% 증가한다. 10번째 공격 직전 중첩을 소모해 주변 2.5m에 그 공격 기준 피해의 150%를 주고 자신의 HP 1을 소모한다.", PlayerItemCategory.BasicProjectile,
                cardDescription: "연속 공격 시 공속 +6%\n10회 폭발 · 체력 −1"),
            new ItemDefinition("mutant_eye", "돌연변이 안구", "Q·W 기본 공격 피해 +2.5. W 정면 발사축이 묶음마다 좌우 최대 20도 흔들린 뒤 다중탄이 퍼진다. 유지형 광선은 피해 주기마다 판정하며 유도 표적이 있으면 정확히 조준한다.", PlayerItemCategory.BasicProjectile,
                cardDescription: "기본 공격 피해 +2.5\nW 조준 좌우 20° 흔들림"),
            new ItemDefinition("organ_tentacle", "장기 촉수", "1.2초마다 반경 4.5m 안에서 벽에 가리지 않은 가까운 적 최대 2명에게 공격력의 30% 피해를 준다(최소 0.1). 같은 거리에서는 먼저 생성된 적을 우선한다.", PlayerItemCategory.BasicProjectile,
                cardDescription: "가까운 적 최대 2명 타격\n1.2초마다 공격력의 30%"),
            new ItemDefinition("rampage_bloodflow", "폭주 혈류", "실제로 걸은 시간 8초마다 Q·W 기본 피해 +0.25(최대 3중첩, +0.75). 걷지 않는 시간이 4초 이어질 때마다 1중첩 감소한다. 걷던 시간은 보존하며 대시·강제 이동은 정지로 센다.", PlayerItemCategory.BasicProjectile,
                cardDescription: "걷기 8초당 기본 피해 +0.25\n정지 4초당 1중첩 감소"),
            new ItemDefinition("muscle_spasm", "근육 경련", "Q 기본 공격의 검격과 수평 적중 범위가 1.7배가 되고 Q 공격속도가 20% 감소한다. W와 직업 스킬은 그대로다.", PlayerItemCategory.BasicProjectile,
                cardDescription: "Q 공격 범위 1.7배\nQ 공격속도 -20%"),
            new ItemDefinition("unstable_core", "불안정 핵", "획득 즉시 Q·W 기본 공격 피해 배율을 70~150%에서 균등 추첨한다. 게임 시간 5초마다 새 배율을 쓰며, 이미 발사·예약된 공격은 원래 피해를 유지한다.", PlayerItemCategory.BasicProjectile,
                cardDescription: "기본 공격 피해 70~150%\n5초마다 재추첨"),
            new ItemDefinition("bio_resonance", "생체 공명", "같은 적을 3초 안에 다시 맞힐 때마다 피해 +10%(최대 +30%). 공격의 첫 유효 적중이 대상을 정한다. 부가 타격은 현재 대상에서만 공명을 쌓는다.", PlayerItemCategory.BasicProjectile,
                cardDescription: "같은 적 3초 내 재적중\n피해 +10%씩 · 최대 +30%"),
            new ItemDefinition("blood_pressure_burst", "혈압 폭발", "현재 HP가 최대 HP의 50% 이하이면 기본 공격속도 +20%, 25% 이하이면 총 +40%. Q·W와 유지형 광선의 다음 공격 가능 시각에 반영한다.", PlayerItemCategory.BasicProjectile,
                cardDescription: "HP 50% 이하 공속 +20%\nHP 25% 이하 총 +40%"),
            new ItemDefinition("void_cell", "공허 세포", "Q·W 기본 공격마다 20% 확률로 보이는 적 주변에 추가 탄환 1발을 생성한다. 피해는 다중탄·광선 분산 전 기본 공격 피해의 70%다. 유지형 광선은 일반 W 간격마다 추첨한다.", PlayerItemCategory.BasicProjectile,
                cardDescription: "기본 공격 시 20% 확률\n적 옆에 70% 피해 탄환"),
            new ItemDefinition("forbidden_growth", "금단 성장", "최대 HP -2(최소 1), 공격력 +3. 현재 HP가 새 최대치를 넘으면 그만큼만 줄어든다.", PlayerItemCategory.BasicProjectile,
                cardDescription: "최대 HP -2\n공격력 +3"),
            new ItemDefinition("overclock_nerve", "과속 신경", "최대 HP -2(최소 1), 이동속도 +2. 이동속도 보너스는 일반 걷기에 적용된다.", PlayerItemCategory.BasicProjectile,
                cardDescription: "최대 HP -2\n이동속도 +2"),
            new ItemDefinition("blood_contract", "피의 계약", "적 20명 처치마다 최대 HP +1(상한 20), 실제 증가분만큼 현재 HP 회복(최대 4회). 계약 중 방어 후 피해가 남은 피격 4회마다 그 타격에 피해 1 추가. 80킬 달성 즉시 해제.", PlayerItemCategory.BasicProjectile,
                cardDescription: "20킬 최대HP+1·증가분 회복\n80킬 전 4회 피격마다 피해 +1"),
            new ItemDefinition("hyperplasia_heart", "과증식 심장", "잃은 HP 비율 × 3만큼 Q·W 기본 피해가 증가한다. 공격을 시작할 때의 현재·최대 HP로 계산한다.", PlayerItemCategory.BasicProjectile,
                cardDescription: "잃은 HP 비율 × 3\nQ·W 기본 피해에 추가"),
            new ItemDefinition("decay_organ", "부패 장기", "누적 전투 시간 90초마다 Q·W 기본 피해 +0.5(최대 +3). 전투를 벗어나면 남은 시간이 보존된다.", PlayerItemCategory.BasicProjectile,
                cardDescription: "누적 전투 90초마다\nQ·W 피해 +0.5 (최대 +3)"),
            new ItemDefinition("rupture_muscle", "파열 근육", "Q·W 기본 공격 2회마다 다음 기본 공격 피해 +1, 이동속도 -0.15(최대 3중첩). 마지막 기본 공격 후 3초마다 1중첩 감소한다. 다중탄은 한 묶음, 유지형 광선은 일반 W 주기마다 1회로 센다.", PlayerItemCategory.BasicProjectile,
                cardDescription: "2회 공격마다 피해 +1\n이속 -0.15 · 최대 3중첩"),
            new ItemDefinition("imperfect_regeneration", "불완전 재생", "최대 HP -2(최소 1). 피격으로 HP가 줄면 2초 뒤 HP 1 회복. 연속 피격은 예약을 갱신하지 않으며, 회복 예정 시각부터 15초 동안 다시 발동하지 않는다.", PlayerItemCategory.BasicProjectile,
                cardDescription: "최대 HP -2 · 쿨 15초\n피격 2초 뒤 HP 1 회복"),
            new ItemDefinition("severance_reflex", "절단 반사", "피격으로 HP가 줄면 3초간 Q·W 기본 피해 +3. 다시 맞으면 지속시간만 갱신된다.", PlayerItemCategory.BasicProjectile,
                cardDescription: "피격 후 3초간\nQ·W 기본 피해 +3"),
            new ItemDefinition("ciliated_sole", "섬모 신발", "일반 대시를 정상 완료하면 1초간 걷기 이동속도 +3. 발동부터 2초 뒤 다시 발동할 수 있다.", PlayerItemCategory.BasicProjectile,
                cardDescription: "일반 대시 완료 후 이속 +3\n1초 지속 · 재발동 2초"),
            new ItemDefinition("friction_mucus", "마찰 점액", "일반 대시를 시작한 위치에 반경 3m의 점액 흔적을 1.8초간 남긴다. 안에 있는 적의 이동속도를 25% 줄이며 새 흔적이 이전 흔적을 교체한다.", PlayerItemCategory.BasicProjectile,
                cardDescription: "일반 대시 출발점에 점액\n반경 3m · 1.8초 · 적 둔화 25%"),
            new ItemDefinition("afterimage_fiber", "잔상 근섬유", "일반 대시를 시작할 때마다 1.3초 안에 처음 Q·W가 직접 적중한 적에게 즉시 공격력의 50%만큼 추가 피해를 준다.", PlayerItemCategory.BasicProjectile,
                cardDescription: "대시마다 1.3초 내 첫 Q·W 적중\n즉시 공격력 50% 추가 피해"),
            new ItemDefinition("elastic_joint", "탄성 관절", "걷다가 이동 방향을 100° 이상 바꾸면 1초간 걷기 이동속도 +2. 발동부터 2.5초 뒤 다시 발동할 수 있다.", PlayerItemCategory.BasicProjectile,
                cardDescription: "걷다가 100° 이상 전환\n1초간 이속 +2"),
            new ItemDefinition("pressure_pouch", "압력 주머니", "일반 대시를 정상 완료하면 도착점 반경 3m 안의 잡몹을 반경 밖으로 밀어낸다. 벽이나 지형에 막히면 그 앞에서 멈춘다. 발동 간격 3초.", PlayerItemCategory.BasicProjectile,
                cardDescription: "대시 완료 · 반경 3m\n반경 밖 밀침 · 쿨 3초"),
            new ItemDefinition("twin_step", "쌍박 보행", "일반 대시를 끝내고 1.5초 안에 실제로 1.5m 이상 걸으면 그 대시의 남은 대기시간이 최대 0.25초 줄어든다. 대시당 한 번, 발동 간격 4초.", PlayerItemCategory.BasicProjectile,
                cardDescription: "대시 후 1.5초 내 1.5m 걷기\n대시 대기 -0.25초 · 쿨 4초"),
            new ItemDefinition("frozen_fissure", "동결 균열", "둔화된 적에게 E·R이 처음 적중하면 가장 강한 둔화의 남은 시간을 최대 0.75초 소모하고 공격력 55%의 추가 피해. 대상별 발동 간격 6초, 시전당 최대 2명.", PlayerItemCategory.BasicProjectile,
                cardDescription: "E·R로 둔화 0.75초 소모\n공격력 55% 피해 · 최대 2명"),
            new ItemDefinition("bloodtrail_receptor", "혈흔 추적기", "수평 4m 안에서 가장 가까운 출혈 중인 적을 향해 ±40° 이내로 걸을 때 이동속도 +2.", PlayerItemCategory.BasicProjectile,
                cardDescription: "4m 내 출혈 적을 향해 걷기\n±40°에서 이동속도 +2"),
            new ItemDefinition("clot_disruptor", "응고 방해소", "출혈 중인 적에게 Q·W가 직접 적중하면 예정된 출혈 1틱을 앞당겨 적용한다. 대상별 발동 간격 4초.", PlayerItemCategory.BasicProjectile,
                cardDescription: "출혈 적에게 Q·W 적중\n출혈 1틱 즉시 · 대상별 4초"),
            new ItemDefinition("compound_antigen", "복합 항원", "독·출혈·둔화 중 2종 이상이 걸린 적에게 E·R이 처음 직접 적중하면 해당 피해 +22%. 대상별 발동 간격 6초, 시전당 최대 2명.", PlayerItemCategory.BasicProjectile,
                cardDescription: "독·출혈·둔화 중 2종 이상\nE·R 첫 적중 피해 +22%"),
            new ItemDefinition("nerve_wick", "신경 심지", "출혈 중인 적에게 직접 공격으로 중독을 새로 걸면 즉시 공격력의 25% 추가 피해. 모든 독이 사라지면 다시 발동할 수 있으며, 대상별 발동 간격은 5초.", PlayerItemCategory.BasicProjectile,
                cardDescription: "출혈 적 첫 중독 시\n공격력 25% 피해 · 대상별 5초"),
            new ItemDefinition("slow_coagulum", "한랭 응고체", "둔화와 출혈이 걸린 적에게 Q가 직접 적중하면 기존 간격으로 출혈 1틱을 마지막에 추가한다. 같은 출혈 부여당 한 번, Q 한 번에 최대 1명.", PlayerItemCategory.BasicProjectile,
                cardDescription: "둔화·출혈 적 Q 적중\n출혈 1틱 추가 · 최대 1명"),
            new ItemDefinition("serum_leech", "혈청 흡착체", "독과 출혈이 모두 걸린 서로 다른 적 6명을 처치하면 체력 1 회복. 회복 후 12초간 처치 누적 중지. 체력이 가득 차면 누적을 보관한다.", PlayerItemCategory.BasicProjectile,
                cardDescription: "독·출혈 적 6명 처치 시\n체력 +1 · 누적 정지 12초"),
            new ItemDefinition("cold_bloom", "냉포 발아체", "둔화 중인 일반 적을 처치하면 반경 1.5m 안의 일반 적 최대 2명에게 1.2초 동안 15% 둔화를 전파한다. 발동 간격 4초. 이 둔화만 걸린 적은 다시 전파하지 않는다.", PlayerItemCategory.BasicProjectile,
                cardDescription: "둔화 일반 적 처치 시 1.5m\n최대 2명 · 15% 둔화 1.2초"),
            new ItemDefinition("bio_gamble", "생체 도박", "레벨업 때 선택한 능력치 증가량이 0배(20%), 1배(60%), 2배(20%) 중 하나로 결정된다.", PlayerItemCategory.BasicProjectile,
                cardDescription: "레벨업 능력치 증가량\n0배20%  1배60%  2배20%"),
            new ItemDefinition("exoskeleton", "외골격", "피격 피해를 하트 반 칸(1 HP)으로 고정한다. 이동속도 40% 감소.", PlayerItemCategory.BasicProjectile,
                cardDescription: "피격 피해 반 칸 고정\n이동속도 -40%"),
            new ItemDefinition("reflective_skin", "반사 피부", "피격으로 실제 잃은 체력의 75%를 공격자에게 반사한다.", PlayerItemCategory.BasicProjectile,
                cardDescription: "잃은 체력의 75%를\n공격자에게 반사"),
            new ItemDefinition("bio_barrier", "생체 장막", "정지 0.5초마다 받는 피해 10% 감소 (최대 30%)", PlayerItemCategory.BasicProjectile,
                cardDescription: "멈춰 있으면 받는 피해 감소\n최대 30%"),
            new ItemDefinition("split_regeneration", "분열 재생", "한 런에 한 번, 체력이 0이 되기 직전 체력 4로 부활하고 1.5초 무적", PlayerItemCategory.BasicProjectile,
                cardDescription: "모험당 1회 부활\n체력 4 · 1.5초 무적"),
            new ItemDefinition("infected_host", "감염 숙주", "일반 적 처치 시 15% 확률로 6초간 숙주를 소환한다(최대 2명). 숙주는 소환 시 공격력의 30%로 근접 공격한다.", PlayerItemCategory.BasicProjectile,
                cardDescription: "잡몹 처치 시 15% 소환\n6초 · 피해 30% · 최대 2명"),
            new ItemDefinition("spore_colony", "포자 군집", "8초마다 포자 한 마리를 소환한다. 포자는 최대 6초 동안 적을 쫓고, 적 하나에 닿으면 소환 시 공격력의 100% 피해를 한 번 주고 사라진다.", PlayerItemCategory.BasicProjectile,
                cardDescription: "8초마다 포자 · 수명 6초\n적 하나에 돌진 · 피해 100%"),
            new ItemDefinition("blood_drone", "혈액 드론", "1초마다 가까운 적에게 공격력의 25% 피해", PlayerItemCategory.BasicProjectile,
                cardDescription: "1초마다 가까운 적에게\n공격력의 25% 피해"),
            new ItemDefinition("guardian_organ", "수호 장기", "플레이어 주변을 맴돌며 4초마다 적 투사체 하나 방어", PlayerItemCategory.BasicProjectile,
                cardDescription: "4초마다 적 탄환 1개 방어"),
            new ItemDefinition("tentacle_colony", "촉수 군체", "3초마다 5.5m 안의 가까운 적 최대 2명에게 1.2초간 50% 둔화를 걸고, 발동 시 공격력의 10% 피해를 한 번씩 준다.", PlayerItemCategory.BasicProjectile,
                cardDescription: "3초마다 2명 · 피해 10%\n1.2초간 50% 둔화"),
            new ItemDefinition("electric_neural_network", "전기 신경망", "적 처치 시 6m 안의 가까운 적에게 전류가 옮겨 가며 최대 3명에게 각각 고정 피해 1을 준다. 대기시간 5초.", PlayerItemCategory.BasicProjectile,
                cardDescription: "처치 시 6m 내 3명까지 전이\n고정 피해 1 · 대기 5초"),
            new ItemDefinition("infection_transference", "감염 전이", "적 처치 시 4.5m 안의 가까운 적 최대 3명을 감염시킨다. 3초간 1초마다 고정 피해 0.5. 대기시간 5초.", PlayerItemCategory.BasicProjectile,
                cardDescription: "처치 시 최대 3명 · 대기 5초\n3초간 초당 감염 피해 0.5"),
            new ItemDefinition("macrophage", "대식 세포", "유효 처치마다 공격력 +0.2, 최대 5중첩. 처치할 때마다 전체 중첩의 남은 시간이 5초로 갱신된다.", PlayerItemCategory.BasicProjectile,
                cardDescription: "처치 시 공격력 +0.2\n최대 5중첩 · 5초 갱신"),
            new ItemDefinition("gluttonous_organ", "폭식 장기", "유효 처치마다 이동속도 +0.5, 최대 4중첩. 처치할 때마다 전체 이속 중첩의 남은 시간이 3초로 갱신된다.", PlayerItemCategory.BasicProjectile,
                cardDescription: "처치 시 이속 +0.5\n최대 4중첩 · 3초 갱신"),
            new ItemDefinition("heart_sniper", "심장 저격", "적중 직전 적 체력이 60% 이상이면 Q·W와 직업 E·R 직접 피해가 25% 증가한다. 분열탄도 맞힌 적의 체력으로 판정한다.", PlayerItemCategory.BasicProjectile,
                cardDescription: "적중 전 적 체력 60% 이상\n직접 공격 피해 +25%"),
            new ItemDefinition("bloodflow_acceleration", "혈류 가속", "수평 거리 9m 이내에 살아 있는 보스 또는 엘리트가 있으면 Q·W 기본 공격속도가 25% 증가한다. 여러 마리가 있어도 한 번만 적용된다.", PlayerItemCategory.BasicProjectile,
                cardDescription: "보스·엘리트 9m 이내\nQ·W 공격속도 +25%"),
            new ItemDefinition("focused_nerve", "집중 신경", "Q 사용 또는 W 발사 시 수평 6m 이내의 살아 있는 적이 0~1명이면 기본 공격 피해 +0.5, 2~3명이면 +0.25. 4명 이상이면 추가 피해가 없다.", PlayerItemCategory.BasicProjectile,
                cardDescription: "6m 내 0~1명 기본 피해 +0.5\n2~3명 기본 피해 +0.25"),
            new ItemDefinition("execution_instinct", "처형 본능", "기본 공격 또는 그 파생 타격이 막히지 않고 적의 남은 체력이 10% 미만이면 20% 확률로 처형한다. 보스·엘리트에게는 발동한 타격 피해의 50%를 추가한다.", PlayerItemCategory.BasicProjectile,
                cardDescription: "HP 10% 미만 · 20%로 처형\n보스·엘리트는 추가 피해 50%"),
            new ItemDefinition("berserk_cell", "광폭 세포", "보스 전투 시작 시 보유하고 있으면 전투당 한 번, 15초간 공격력 +0.5, 이동속도 +0.5, 기본 공격속도 +25%.", PlayerItemCategory.BasicProjectile,
                cardDescription: "보스전 첫 15초 · 공속 +25%\n공격력·이속 각각 +0.5"),
            new ItemDefinition("unstable_cell", "불안정 세포", "W 일반탄은 탄마다 기본 탄속의 50~150%로 발사된다. 탄속 80% 이하면 그 탄의 피해가 130%가 된다. 광선은 피해 주기마다 한 번 추첨해 모든 줄이 결과를 공유하고, 증식 광선은 원래 결과를 유지한다.", PlayerItemCategory.BasicProjectile,
                cardDescription: "W 탄속 50~150%\n탄속 80% 이하 피해 130%"),
            new ItemDefinition("grotesque_growth", "기괴 성장", "획득 즉시, 이후 10초마다 소형 또는 대형을 각각 50% 확률로 뽑는다. 소형은 몸 크기 75%·이동속도 +1, 대형은 몸 크기 135%·공격력 +0.5·이동속도 -0.5.", PlayerItemCategory.BasicProjectile,
                cardDescription: "10초마다 변신 · 소형 이속 +1\n대형 공격력 +0.5·이속 -0.5"),
            new ItemDefinition("mutation_rampage", "돌연변이 폭주", "획득 즉시, 이후 15초마다 공격력·이동속도·공격속도 중 하나가 7초간 변한다. 강화 60%(+1·+1·+50%), 약화 40%(-0.5·-0.75·-25%).", PlayerItemCategory.BasicProjectile,
                cardDescription: "15초마다 능력치 하나 변이\n7초간 강화 60%·약화 40%"),
            new ItemDefinition("parasitic_bomb", "기생 폭탄", "적 처치 시 20% 확률로 처치 위치에서 폭발해 반경 4m 안의 적에게 현재 공격력의 100% 피해를 준다. 폭발로 처치한 적은 피의 계약에만 집계한다.", PlayerItemCategory.BasicProjectile,
                cardDescription: "처치 시 20% 확률로 폭발\n반경 4m · 공격력 100%"),
            new ItemDefinition("frenzy_hormone", "광란 호르몬", "HP를 잃고 생존하면 공격력 +0.5·이동속도 +1·공격속도 +20% 중 하나가 같은 확률로 3초간 적용된다. 발동한 피격부터 대기시간 8초.", PlayerItemCategory.BasicProjectile,
                cardDescription: "피격 무작위 강화 3초·쿨 8초\n공격+0.5·이속+1·공속+20%"),
            new ItemDefinition("compressed_alveolus", "압축 폐포", "Q·W를 2초간 쓰지 않으면 다음 Q·W에 공격력 60%의 압력파 추가. 최소 피해 1, 전방 2.4m·120° 이내 최대 5명.", PlayerItemCategory.AttackStyle,
                cardDescription: "Q·W를 2초 쉬면 다음 공격에\n공격력 60% 압력파 · 최대 5명"),
            new ItemDefinition("suture_stinger", "봉합 침", "W의 첫 유효 적중 대상에게 0.4초 뒤 해당 피해의 35%를 추가한다. 최소 피해 1, 공격 1회당 1명, 내부 대기 1.2초.", PlayerItemCategory.AttackStyle,
                cardDescription: "W 첫 적중 0.4초 뒤\n35% 추가 피해 · 쿨 1.2초"),
            new ItemDefinition("orbit_vesicle", "회전 혈소낭", "W 4회마다 혈소낭이 반경 1.2m를 0.35초간 반 바퀴 돌며 최대 2명에게 공격력 25%씩 한 번 피해를 준다. 발사 후 공격력 60%로 같은 적을 다시 맞힐 수 있다.", PlayerItemCategory.AttackStyle,
                cardDescription: "W 4회마다 회전 후 발사\n회전 25% · 발사 60%"),
            new ItemDefinition("distance_lens", "원거리 수정체", "W·E·R 직접 피해가 수평 3m 이상이면 10%, 5m 이상이면 20% 증가한다. 공격 시작 위치와 적중 순간의 적 위치 사이 거리로 대상마다 판정한다. 광선 포함, 지속·파생 피해 제외.", PlayerItemCategory.AttackStyle,
                cardDescription: "W·E·R 직접 피해\n3m 이상 +10% · 5m 이상 +20%"),
            new ItemDefinition("burst_valve", "교차 판막", "1.5초 내 Q→W는 피해 +25%와 탄속 +30%, W→Q는 피해 +15%와 범위 +35%(근육 경련과 합쳐 최대 2배). 같은 공격은 시간만 갱신한다. 다중탄은 한 묶음, 유지형 광선은 W 한 주기를 강화한다.", PlayerItemCategory.AttackStyle,
                cardDescription: "1.5초 Q→W 피해+25% 탄속+30%\nW→Q 피해+15% 범위+35%"),
            new ItemDefinition("reflex_ganglion", "반사 신경절", "E·R 직접 적중 후 3초 내 다음 Q·W 한 번의 피해 +40%. 빗나가도 소모. 다중탄은 한 묶음, 광선은 첫 피해 판정만. 내부 대기 3초.", PlayerItemCategory.AttackStyle,
                cardDescription: "E·R 적중 후 3초 내 다음 Q·W\n피해 +40% · 빗나가도 소모"),
            new ItemDefinition("resonant_bone", "공명 골편", "E·R 한 번으로 서로 다른 적 3명을 맞히면 세 번째 적 위치에서 골편이 터진다. 반경 1.8m 내 최대 5명에게 공격력 60% 피해. 최소 1, 시전당 1회, 내부 대기 4초.", PlayerItemCategory.AttackStyle,
                cardDescription: "E·R 한 번에 3명 적중 시\n공격력 60% 골편 폭발 · 쿨 4초"),
            new ItemDefinition("mana_reservoir", "마력 저류낭", "Q·W가 6회 직접 적중하면 다음 E의 직접 피해 +30%. 다중탄·관통은 한 묶음당 1회, 광선은 기본 공격 간격마다 1회. 최대 6회 충전.", PlayerItemCategory.AttackStyle,
                cardDescription: "기본 공격 6회 적중 후\n다음 E 직접 피해 +30%"),
            new ItemDefinition("differentiation_cell", "분화 줄기세포", "E 사용 시 추가 공격 1회. 전사는 2m·100° 검격으로 공격력 50%씩 최대 3명, 궁수는 6m 관통 화살로 75%씩 최대 2명, 마법사는 0.45초 뒤 반경 2.5m 파동으로 40%씩 최대 4명.", PlayerItemCategory.AttackStyle,
                cardDescription: "E 사용 시 직업별 추가 공격\n전사 50%·궁수 75%·법사 40%"),
            new ItemDefinition("residual_muscle", "잔류 근섬유", "R 사용 후 3초 내에 R을 다시 누르면 출발점으로 1회 복귀. 동작 종료 0.25초 후부터 최대 8m, 벽 통과·추가 무적 없음.", PlayerItemCategory.AttackStyle,
                cardDescription: "3초 내 R 재입력 시\n출발점 복귀 1회 · 최대 8m"),
            new ItemDefinition("medulla_valve", "연수 판막", "E·R이 동시에 재사용 대기 중이면 두 스킬의 대기시간 회복 속도 +25%. 기본 대기시간 대비 총 단축 상한 40%.", PlayerItemCategory.AttackStyle,
                cardDescription: "E·R 동시 대기 중\n두 스킬 쿨 회복 속도 +25%"),
            new ItemDefinition("paired_nerve", "쌍신경 매듭", "E로 직접 맞힌 적에게 5초간 표식. 같은 적을 R로 직접 맞히면 첫 피해 +30% 후 표식 소모. R 한 번당 1명, 내부 대기 8초.", PlayerItemCategory.AttackStyle,
                cardDescription: "E 적중 후 5초 내 같은 적에게\n첫 R 직격 +30% · 쿨 8초"),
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
            foreach (var item in PiercingItemCatalog.Items) result.Add(item.Id,
                new ItemDefinition(item.Id, item.Name, item.Description, PlayerItemCategory.BasicProjectile, item.CardDescription));
            foreach (var item in BeamItemCatalog.Items) result.Add(item.Id,
                new ItemDefinition(item.Id, item.Name, item.Description, PlayerItemCategory.BasicProjectile, item.CardDescription));
            foreach (var item in SplitItemCatalog.Items) result.Add(item.Id,
                new ItemDefinition(item.Id, item.Name, item.Description, PlayerItemCategory.BasicProjectile, item.CardDescription));
            foreach (var item in BleedItemCatalog.Items) result.Add(item.Id,
                new ItemDefinition(item.Id, item.Name, item.Description, PlayerItemCategory.BasicProjectile, item.CardDescription));
            foreach (var item in RecoveryItemCatalog.Items) result.Add(item.Id,
                new ItemDefinition(item.Id, item.Name, item.Description, PlayerItemCategory.BasicProjectile, item.CardDescription));
            foreach (var item in ShieldItemCatalog.Items) result.Add(item.Id,
                new ItemDefinition(item.Id, item.Name, item.Description, PlayerItemCategory.BasicProjectile, item.CardDescription));
            foreach (var item in SlowItemCatalog.Items) result.Add(item.Id,
                new ItemDefinition(item.Id, item.Name, item.Description, PlayerItemCategory.BasicProjectile, item.CardDescription));
            foreach (var item in PoisonItemCatalog.Items) result.Add(item.Id,
                new ItemDefinition(item.Id, item.Name, item.Description, PlayerItemCategory.BasicProjectile, item.CardDescription));
            foreach (var item in WallReflectionCatalog.Items) result.Add(item.Id,
                new ItemDefinition(item.Id, item.Name, item.Description, PlayerItemCategory.BasicProjectile, item.CardDescription));
            foreach (var item in AcidItemCatalog.Items) result.Add(item.Id,
                new ItemDefinition(item.Id, item.Name, item.Description, PlayerItemCategory.BasicProjectile, item.CardDescription));
            foreach (var item in PlayerStatItemCatalog.Items) result.Add(item.Id, new ItemDefinition(item.Id, item.Name, item.Description,
                item.Stat == CharacterStatType.MaxHealth ? PlayerItemCategory.SurvivalDefense : PlayerItemCategory.AttackStyle, item.CardDescription));
            return result;
        }
    }
}
