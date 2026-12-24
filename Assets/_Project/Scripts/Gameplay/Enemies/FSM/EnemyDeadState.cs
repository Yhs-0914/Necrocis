namespace Necrocis
{
    /// <summary>
    /// 사망 상태: 콜라이더 비활성화 → 경험치 부여 → 사망 애니메이션 재생 → 풀로 반환
    /// </summary>
    public class EnemyDeadState : IEnemyState
    {
        public static readonly EnemyDeadState Instance = new EnemyDeadState();

        public void Enter(EnemyController enemy)
        {
            enemy.DisableCollider();
            enemy.GrantExp();

            // 엘리트 사망 특수 효과 (분열, 잔해 등)
            if (enemy.IsElite)
            {
                enemy.HandleEliteDeath();
            }

            // 사망 애니메이션 재생 시작
            enemy.PlayDeathAnimation(null);
        }

        public void Update(EnemyController enemy, float deltaTime)
        {
            if (enemy.IsDeathAnimPlaying) enemy.TickDeathFade(deltaTime);
            if (!enemy.IsDeathAnimPlaying) enemy.ReleaseToPool();
        }

        public void Exit(EnemyController enemy) { }
    }
}
