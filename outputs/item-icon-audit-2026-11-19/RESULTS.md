# 아이템 카드 아이콘 대조

2026-11-19 · 로컬 순차 구현 작업본 · Unity 6000.3.9f1의 Hub 실측. 노션에 번호가 있는 등록 아이템 84개 모두 현재 도감의 01~08번 비교판에 포함된다. 표시용 이미지에서 번호별 그림을 B 원본 160개와 대조했고, Unity가 참조한 PNG는 원본 파일의 SHA-256 및 기존 게임 리비전과 비교했다.

노션 일치 30개, 기존 게임 그림 54개, 도감 밖 미연결 2개. 기존 그림 54개에는 유지 대상 48개와 제외 결정 후 아직 등록된 6개가 포함된다.

**2026-11-19 카드 이미지 결정.** 008 관통 점액, 011 광선 기관, 014 분열 조직, 071 반사 피부는 현재 게임에 연결된 붉은 아이콘을 최종 카드 이미지로 사용한다.

[현재 노션 도감](https://app.notion.com/p/Necrocis-160-41480f66dafa80a28368e3eda16a12ca) · [대표 4개 이미지 대조](game-notion.png) · [Unity 실측](runtime.json) · [파일별 근거](audit.json)

| 번호 | 카드 | 게임 ID | 현재 그림 |
| --- | --- | --- | --- |
| 001 | 응축 근육 | `dense_muscle` | 노션 일치 |
| 002 | 경화 근육 | `hardened_muscle` | 노션 일치 |
| 003 | 생명 세포 | `vital_cell` | 노션 일치 |
| 004 | 생명 장기 | `vital_organ` | 노션 일치 |
| 005 | 신속 세포 | `swift_cell` | 노션 일치 |
| 006 | 탄성 섬유 | `elastic_fiber` | 노션 일치 |
| 007 | 묽은 점액 | `dilute_mucus` | 노션 일치 |
| 008 | 관통 점액 | `piercing_mucus` | 기존 게임 그림 · 붉은 아이콘 채택 |
| 009 | 결속 점액 | `binding_mucus` | 노션 일치 |
| 010 | 발광 조직 | `luminous_tissue` | 노션 일치 |
| 011 | 광선 기관 | `beam_organ` | 기존 게임 그림 · 붉은 아이콘 채택 |
| 012 | 집광 기관 | `focusing_organ` | 노션 일치 |
| 013 | 갈라진 조직 | `split_fragment` | 노션 일치 |
| 014 | 분열 조직 | `split_tissue` | 기존 게임 그림 · 붉은 아이콘 채택 |
| 015 | 방사 조직 | `radial_tissue` | 노션 일치 |
| 016 | 산성 누출 | `acid_leak` | 노션 일치 |
| 017 | 산성 파열 | `acidic_rupture` | 노션 일치 |
| 018 | 위산 낭종 | `acid_cyst` | 노션 일치 |
| 019 | 탄성 혈관 | `elastic_vessel` | 노션 일치 |
| 020 | 혈관 반사 | `vascular_reflection` | 노션 일치 |
| 021 | 겹벽 혈관 | `layered_vessel` | 노션 일치 |
| 022 | 희석 점막 | `dilute_mucosa` | 노션 일치 |
| 023 | 독성 점막 | `toxic_mucosa` | 노션 일치 |
| 024 | 농축 점막 | `concentrated_mucosa` | 노션 일치 |
| 025 | 냉각 신경 | `cooling_nerve` | 노션 일치 |
| 026 | 빙결 신경 | `freezing_nerve` | 노션 일치 |
| 027 | 서리 신경절 | `frost_ganglion` | 노션 일치 |
| 028 | 파열 모세혈관 | `ruptured_capillary` | 노션 일치 |
| 029 | 출혈 기관 | `hemorrhage_organ` | 노션 일치 |
| 030 | 분출 혈관 | `spurting_vessel` | 노션 일치 |
| 031 | 응고막 | `clot_membrane` | 노션 일치 |
| 032 | 혈소판 막 | `platelet_membrane` | 노션 일치 |
| 033 | 응집 혈소판 | `aggregated_platelets` | 노션 일치 |
| 035 | 회복 인자 | `recovery_factor` | 기존 게임 그림 |
| 038 | 혈액 드론 | `blood_drone` | 기존 게임 그림 · 제외 결정 |
| 041 | 수호 장기 | `guardian_organ` | 기존 게임 그림 · 제외 결정 |
| 043 | 이중핵 | `double_core` | 기존 게임 그림 |
| 044 | 삼중핵 | `triple_core` | 기존 게임 그림 |
| 045 | 유도 세포 | `homing_cell` | 기존 게임 그림 |
| 046 | 비대 세포 | `hypertrophy_cell` | 기존 게임 그림 |
| 047 | 역류 장기 | `reflux_organ` | 기존 게임 그림 |
| 048 | 후두 신경 | `laryngeal_nerve` | 기존 게임 그림 |
| 049 | 폭발 혈구 | `explosive_blood_cell` | 기존 게임 그림 |
| 050 | 세포 증식 | `cell_proliferation` | 기존 게임 그림 |
| 051 | 맥동 탄환 | `pulse_bullet` | 기존 게임 그림 · 제외 결정 |
| 052 | 과열 기관 | `overheated_organ` | 기존 게임 그림 |
| 053 | 돌연변이 안구 | `mutant_eye` | 기존 게임 그림 |
| 054 | 장기 촉수 | `organ_tentacle` | 기존 게임 그림 |
| 055 | 폭주 혈류 | `rampage_bloodflow` | 기존 게임 그림 |
| 056 | 근육 경련 | `muscle_spasm` | 기존 게임 그림 |
| 057 | 불안정 핵 | `unstable_core` | 기존 게임 그림 |
| 058 | 생체 공명 | `bio_resonance` | 기존 게임 그림 |
| 059 | 혈압 폭발 | `blood_pressure_burst` | 기존 게임 그림 |
| 060 | 공허 세포 | `void_cell` | 기존 게임 그림 |
| 061 | 금단 성장 | `forbidden_growth` | 기존 게임 그림 |
| 062 | 과속 신경 | `overclock_nerve` | 기존 게임 그림 |
| 063 | 피의 계약 | `blood_contract` | 기존 게임 그림 |
| 064 | 과증식 심장 | `hyperplasia_heart` | 기존 게임 그림 |
| 065 | 부패 장기 | `decay_organ` | 기존 게임 그림 |
| 066 | 파열 근육 | `rupture_muscle` | 기존 게임 그림 |
| 067 | 불완전 재생 | `imperfect_regeneration` | 기존 게임 그림 |
| 068 | 절단 반사 | `severance_reflex` | 기존 게임 그림 |
| 069 | 생체 도박 | `bio_gamble` | 기존 게임 그림 |
| 070 | 외골격 | `exoskeleton` | 기존 게임 그림 |
| 071 | 반사 피부 | `reflective_skin` | 기존 게임 그림 · 붉은 아이콘 채택 |
| 072 | 생체 장막 | `bio_barrier` | 기존 게임 그림 |
| 073 | 분열 재생 | `split_regeneration` | 기존 게임 그림 |
| 074 | 감염 숙주 | `infected_host` | 기존 게임 그림 · 제외 결정 |
| 075 | 포자 군집 | `spore_colony` | 기존 게임 그림 · 제외 결정 |
| 076 | 촉수 군체 | `tentacle_colony` | 기존 게임 그림 · 제외 결정 |
| 077 | 전기 신경망 | `electric_neural_network` | 기존 게임 그림 |
| 078 | 감염 전이 | `infection_transference` | 기존 게임 그림 |
| 079 | 대식 세포 | `macrophage` | 기존 게임 그림 |
| 080 | 폭식 장기 | `gluttonous_organ` | 기존 게임 그림 |
| 081 | 심장 저격 | `heart_sniper` | 기존 게임 그림 |
| 082 | 혈류 가속 | `bloodflow_acceleration` | 기존 게임 그림 |
| 083 | 집중 신경 | `focused_nerve` | 기존 게임 그림 |
| 084 | 처형 본능 | `execution_instinct` | 기존 게임 그림 |
| 085 | 광폭 세포 | `berserk_cell` | 기존 게임 그림 |
| 086 | 불안정 세포 | `unstable_cell` | 기존 게임 그림 |
| 087 | 기괴 성장 | `grotesque_growth` | 기존 게임 그림 |
| 088 | 돌연변이 폭주 | `mutation_rampage` | 기존 게임 그림 |
| 089 | 기생 폭탄 | `parasitic_bomb` | 기존 게임 그림 |
| 090 | 광란 호르몬 | `frenzy_hormone` | 기존 게임 그림 |
| 도감 밖 | 활성 섬유 | `active_fiber` | 도감 밖 · 미연결 |
| 도감 밖 | 신장 섬유 | `elongated_fiber` | 도감 밖 · 미연결 |
