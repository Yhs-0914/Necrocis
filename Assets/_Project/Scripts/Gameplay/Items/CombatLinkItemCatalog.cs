using System;
using System.Collections.Generic;

namespace Necrocis
{
    // Source definitions for the F8 port checks. Keep them out of the campaign
    // catalog until the two pairs and the replacement effects have been finalized.
    internal static class CombatLinkItemCatalog
    {
        private static readonly List<PlayerItemManager.PlayerItemEntry> items = new();
        private static readonly Dictionary<string, int> slots = new(StringComparer.OrdinalIgnoreCase);
        internal static IReadOnlyList<PlayerItemManager.PlayerItemEntry> Items => items;
        internal static int IndexOf(string id) => id != null && slots.TryGetValue(id, out int slot) ? slot : -1;

        private static int Register(string id, string name, string description)
        {
            int slot = items.Count;
            slots.Add(id, slot);
            items.Add(new PlayerItemManager.PlayerItemEntry(id, name, description, PlayerItemCategory.AttackStyle));
            return slot;
        }

        internal static readonly int CompressedAlveolus = Register(
            "compressed_alveolus", "압축 폐포", "2.5초간 Q·W를 쓰지 않으면 다음 Q·W에 30% 피해의 부채꼴 파동 추가. 반경 1.8m, 각도 100°.");
        internal static readonly int SutureStinger = Register(
            "suture_stinger", "봉합 침", "W의 첫 적중 대상에 0.4초 뒤 원래 적중 피해의 25% 추가. 공격 1회당 1대상, 내부 대기 0.8초.");
        internal static readonly int OrbitVesicle = Register(
            "orbit_vesicle", "회전 혈소낭", "W 사용 4회마다 40% 피해의 혈소낭 1개 추가. 플레이어 주변 반경 1m를 0.25초 동안 반 바퀴 돈 뒤 공격 방향으로 발사.");
        internal static readonly int DistanceLens = Register(
            "distance_lens", "원거리 수정체", "W 탄이 발사 지점에서 4m 이상 이동한 뒤 처음 적중하면 그 적중 피해 +18%.");
        internal static readonly int BurstValve = Register(
            "burst_valve", "분사 판막", "Q 직후 0.9초 안에 쓴 첫 W에서 35% 피해의 좁은 제트 추가. 2m, 최대 1대상, 내부 대기 2초.");
        internal static readonly int OpeningCartilage = Register(
            "opening_cartilage", "개방 연골", "W를 쓴 뒤 0.9초 안에 사용한 첫 Q의 범위 +20%. 내부 대기 2초.");
        internal static readonly int ReflexGanglion = Register(
            "reflex_ganglion", "반사 신경절", "E·R이 직접 적중하면 2초 안의 첫 Q·W 적중에 그 피해의 30% 추가. 내부 대기 3초.");
        internal static readonly int ResonantBone = Register(
            "resonant_bone", "공명 골편", "E·R 한 번으로 서로 다른 적 3명 이상을 맞히면 마지막 적중 위치 반경 1.4m에 공격력의 45% 충격파. 내부 대기 5초.");
        internal static readonly int ManaReservoir = Register(
            "mana_reservoir", "마력 저류낭", "Q·W 직접 적중 6회 후 다음 E의 직접 피해 +20%. 공격 한 번당 1회 누적, 최대 6.");
        internal static readonly int DifferentiationCell = Register(
            "differentiation_cell", "분화 줄기세포", "E를 쓰면 전사는 전방 1.6m 충격파, 궁수는 3m 잔상 화살, 마법사는 0.45초 후 반경 1.2m 파동. 각 공격력 45%, 시전당 1회.");
        internal static readonly int ResidualMuscle = Register(
            "residual_muscle", "잔류 근섬유", "R을 쓴 뒤 3초 안에 첫 Q 적중 시 맞은 적 주변 반경 1m에 공격력 35% 충격파. R당 1회.");
        internal static readonly int MedullaValve = Register(
            "medulla_valve", "연수 판막", "E로 잡몹을 직접 처치하면 R의 남은 대기시간 0.7초 감소. E 시전당 1회, 내부 대기 4초.");
        internal static readonly int PairedNerve = Register(
            "paired_nerve", "쌍신경 매듭", "E 적중 후 5초 안에 R을 같은 적에게 맞히면 R의 첫 직접 적중 피해 +20%. 내부 대기 8초.");
        internal static readonly int LongSynapse = Register(
            "long_synapse", "장거리 시냅스", "E·R 시전 시점에 플레이어로부터 4m 이상 떨어진 적에게 첫 직접 피해 +15%. 시전당 첫 해당 적중 1회.");
    }
}
