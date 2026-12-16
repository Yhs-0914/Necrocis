using System;
using System.Collections.Generic;

namespace Necrocis
{
    public static class CombatLinkItemCatalog
    {
        public static readonly IReadOnlyList<ItemDefinition> Items = Array.AsReadOnly(new[]
        {
            new ItemDefinition("spiral_fiber", "나선 섬유", "W 탄이 진행 방향 좌우 0.45m로 휘며 전진. 왕복 주기 0.45초. 원래 수명과 기준 피해는 유지.", PlayerItemCategory.AttackStyle),
            new ItemDefinition("compressed_alveolus", "압축 폐포", "2.5초간 Q·W를 쓰지 않으면 다음 Q·W에 30% 피해의 부채꼴 파동 추가. 반경 1.8m, 각도 100°.", PlayerItemCategory.AttackStyle),
            new ItemDefinition("suture_stinger", "봉합 침", "W의 첫 적중 대상에 0.4초 뒤 원래 적중 피해의 25% 추가. 공격 1회당 1대상, 내부 대기 0.8초.", PlayerItemCategory.AttackStyle),
            new ItemDefinition("orbit_vesicle", "회전 혈소낭", "W 사용 4회마다 40% 피해의 혈소낭 1개 추가. 플레이어 주변 반경 1m를 0.25초 동안 반 바퀴 돈 뒤 공격 방향으로 발사.", PlayerItemCategory.AttackStyle),
            new ItemDefinition("spinal_hook", "척추 갈고리", "벽에 막혀 소멸할 W 탄이 벽을 따라 최대 1.4m 더 움직여 첫 적에게 그 탄 피해의 40%를 준다. 탄당 1회. 정상 반사가 가능한 탄은 반사를 우선한다.", PlayerItemCategory.AttackStyle),
            new ItemDefinition("distance_lens", "원거리 수정체", "W 탄이 발사 지점에서 4m 이상 이동한 뒤 처음 적중하면 그 적중 피해 +18%.", PlayerItemCategory.AttackStyle),
            new ItemDefinition("impact_marrow", "충격 골수", "Q 적중 중 플레이어에서 0.9m 이내인 가장 가까운 잡몹 한 명을 공격 방향으로 최대 0.6m 밀어낸다. 유효 적중 대기 1.8초, 벽에서 정지.", PlayerItemCategory.AttackStyle),
            new ItemDefinition("clasping_tendon", "집게 힘줄", "Q로 맞힌 잡몹 중 타격 순간 1.2m 이상 떨어진 첫 대상 한 명을 플레이어 쪽으로 최대 0.4m 당긴다. 내부 대기 2초, 서로의 충돌체 바깥에서 정지.", PlayerItemCategory.AttackStyle),
            new ItemDefinition("burst_valve", "분사 판막", "Q 직후 0.9초 안에 쓴 첫 W에서 35% 피해의 좁은 제트 추가. 2m, 최대 1대상, 내부 대기 2초.", PlayerItemCategory.AttackStyle),
            new ItemDefinition("opening_cartilage", "개방 연골", "W를 쓴 뒤 0.9초 안에 사용한 첫 Q의 범위 +20%. 내부 대기 2초.", PlayerItemCategory.AttackStyle),
            new ItemDefinition("reflex_ganglion", "반사 신경절", "E·R이 직접 적중하면 2초 안의 첫 Q·W 적중에 그 피해의 30% 추가. 내부 대기 3초.", PlayerItemCategory.AttackStyle),
            new ItemDefinition("resonant_bone", "공명 골편", "E·R 한 번으로 서로 다른 적 3명 이상을 맞히면 마지막 적중 위치 반경 1.4m에 공격력의 45% 충격파. 내부 대기 5초.", PlayerItemCategory.AttackStyle),
            new ItemDefinition("mana_reservoir", "마력 저류낭", "Q·W 직접 적중 6회 후 다음 E의 직접 피해 +20%. 공격 한 번당 1회 누적, 최대 6.", PlayerItemCategory.AttackStyle),
            new ItemDefinition("rehearsal_tissue", "복기 조직", "피해를 주는 E·R의 판정이 모두 끝날 때까지 직접 적중 0회면 해당 스킬의 남은 대기시간 20% 감소, 최대 2초. 내부 대기 10초.", PlayerItemCategory.AttackStyle),
            new ItemDefinition("differentiation_cell", "분화 줄기세포", "E를 쓰면 전사는 전방 1.6m 충격파, 궁수는 3m 잔상 화살, 마법사는 0.45초 후 반경 1.2m 파동. 각 공격력 45%, 시전당 1회.", PlayerItemCategory.AttackStyle),
            new ItemDefinition("residual_muscle", "잔류 근섬유", "R을 쓴 뒤 3초 안에 첫 Q 적중 시 맞은 적 주변 반경 1m에 공격력 35% 충격파. R당 1회.", PlayerItemCategory.AttackStyle),
            new ItemDefinition("medulla_valve", "연수 판막", "E로 잡몹을 직접 처치하면 R의 남은 대기시간 0.7초 감소. E 시전당 1회, 내부 대기 4초.", PlayerItemCategory.AttackStyle),
            new ItemDefinition("paired_nerve", "쌍신경 매듭", "E 적중 후 5초 안에 R을 같은 적에게 맞히면 R의 첫 직접 적중 피해 +20%. 내부 대기 8초.", PlayerItemCategory.AttackStyle),
            new ItemDefinition("retaliation_cortex", "반격 피질", "전투 피해로 실제 HP를 잃은 뒤 4초 이내 사용한 첫 E의 직접 피해 +18%. 내부 대기 8초.", PlayerItemCategory.AttackStyle),
            new ItemDefinition("long_synapse", "장거리 시냅스", "E·R 시전 시점에 플레이어로부터 4m 이상 떨어진 적에게 첫 직접 피해 +15%. 시전당 첫 해당 적중 1회.", PlayerItemCategory.AttackStyle),
        });

        public static int IndexOf(string id)
        {
            for (int i = 0; i < Items.Count; i++)
                if (string.Equals(Items[i].ItemId, id, StringComparison.OrdinalIgnoreCase)) return i;
            return -1;
        }
    }
}
