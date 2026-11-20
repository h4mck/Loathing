using UnityEngine;

namespace Loathing
{
    [DisallowMultipleComponent]
    public sealed class StationaryEnemy : MonoBehaviour
    {
        [SerializeField] private PlayerResources target;
        [SerializeField] private Transform attackOrigin;
        [SerializeField, Min(0.1f)] private float attackRange = 6f;
        [SerializeField, Min(0.1f)] private float attackInterval = 3f;
        [SerializeField, Min(1)] private int attackDamage = 8;
        [SerializeField, Min(1)] private int maxHealth = 100;
        [SerializeField] private Collider bodyHitbox;
        [SerializeField] private Collider headHitbox;

        private float nextAttackTime;

        public int Health { get; private set; }

        private void Awake()
        {
            Health = Mathf.Max(1, maxHealth);
        }

        public bool IsHitbox(Collider hitbox)
        {
            return hitbox != null && (hitbox == bodyHitbox || hitbox == headHitbox);
        }

        public void TakeHit(Collider hitbox, int bodyDamage, PlayerResources attacker = null,
            bool aggressive = false, bool instantHeadshot = true)
        {
            if (Health == 0 || !IsHitbox(hitbox))
                return;

            // Точное попадание в голову сразу устраняет этого противника.
            Health = instantHeadshot && hitbox == headHitbox ? 0 : Mathf.Max(0, Health - bodyDamage);
            if (Health == 0)
            {
                // Сначала фиксируем устранение. Повторный TakeHit завершится в начале метода.
                gameObject.SetActive(false);
                if (attacker != null)
                    attacker.GrantEliminationReward(aggressive);
            }
        }

        private void Update()
        {
            // Дальность и видимость проверяем только когда возможна атака.
            if (target == null || target.IsDefeated || attackOrigin == null || Time.time < nextAttackTime)
                return;

            Vector3 origin = attackOrigin.position;
            Vector3 targetPosition = target.transform.position;
            if (Vector3.Distance(origin, targetPosition) > attackRange)
                return;

            // Зоны попадания являются триггерами. Для обзора учитываем твёрдые препятствия.
            if (Physics.Linecast(origin, targetPosition, out RaycastHit hit,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && hit.collider.GetComponentInParent<PlayerResources>() != target)
                return;

            nextAttackTime = Time.time + attackInterval;
            target.TakeDamage(attackDamage);
        }
    }
}
