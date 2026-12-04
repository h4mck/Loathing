using UnityEngine;

namespace Loathing
{
    [DisallowMultipleComponent]
    public sealed class StationaryEnemy : MonoBehaviour
    {
        [SerializeField] private PlayerResources target;
        [SerializeField] private Transform attackOrigin;
        [SerializeField, Min(0.1f)] private float attackRange = 6f;
        [SerializeField, Min(0f)] private float detectionDelay = 1f;
        [SerializeField, Min(0.1f)] private float attackInterval = 3f;
        [SerializeField, Min(1)] private int attackDamage = 8;
        [SerializeField, Min(1)] private int maxHealth = 100;
        [SerializeField] private Collider bodyHitbox;
        [SerializeField] private Collider headHitbox;

        [SerializeField] private bool isHelipadBoss;

        private const float HelipadHalfWidth = 16f;
        private const float HelipadHeightTolerance = 5f;

        private bool IsOnHelipad(Vector3 position)
        {
            Vector3 offset = position - transform.position;
            return Mathf.Abs(offset.x) <= HelipadHalfWidth
                && Mathf.Abs(offset.z) <= HelipadHalfWidth
                && offset.y >= -0.5f && offset.y <= HelipadHeightTolerance;
        }

        private float nextAttackTime;
        private float visibleSince = -1f;

        public int Health { get; private set; }

        private void Awake()
        {
            Health = Mathf.Max(1, maxHealth);
        }

        private void OnDisable()
        {
            visibleSince = -1f;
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
            if (isHelipadBoss && (attacker == null || !IsOnHelipad(attacker.transform.position)))
                return;

            bool headshot = instantHeadshot && hitbox == headHitbox;
            int damage = isHelipadBoss && headshot ? bodyDamage * 2 : bodyDamage;
            Health = headshot && !isHelipadBoss ? 0 : Mathf.Max(0, Health - damage);
            if (Health == 0)
            {
                // Сначала фиксируем устранение. Повторный TakeHit завершится в начале метода.
                gameObject.SetActive(false);
                if (attacker != null)
                    attacker.GrantEliminationReward(aggressive);
            }
        }

        private void OnGUI()
        {
            if (!isHelipadBoss || target == null || target.IsDefeated
                || !IsOnHelipad(target.transform.position) || Event.current.type != EventType.Repaint)
                return;

            float width = Mathf.Min(320f, Screen.width * 0.65f);
            float left = (Screen.width - width) * 0.5f;
            GUI.Box(new Rect(left, 18f, width, 42f), $"Helipad Boss   {Health} / {maxHealth}");
            Color previousColor = GUI.color;
            GUI.color = Health <= maxHealth / 2
                ? new Color(1f, 0.43f, 0.16f) : new Color(0.75f, 0.15f, 0.23f);
            GUI.DrawTexture(new Rect(left + 8f, 42f,
                (width - 16f) * Health / maxHealth, 9f), Texture2D.whiteTexture);
            GUI.color = previousColor;
        }

        private void Update()
        {
            // Обнаружение требует непрерывной видимости, в том числе между атаками.
            if (target == null || target.IsDefeated || attackOrigin == null)
            {
                visibleSince = -1f;
                return;
            }

            Vector3 origin = attackOrigin.position;
            Vector3 targetPosition = target.transform.position;
            if ((isHelipadBoss && !IsOnHelipad(targetPosition))
                || Vector3.Distance(origin, targetPosition) > attackRange)
            {
                visibleSince = -1f;
                return;
            }

            // Зоны попадания являются триггерами. Для обзора учитываем твёрдые препятствия.
            if (Physics.Linecast(origin, targetPosition, out RaycastHit hit,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && hit.collider.GetComponentInParent<PlayerResources>() != target)
            {
                visibleSince = -1f;
                return;
            }

            if (visibleSince < 0f)
                visibleSince = Time.time;

            if (Time.time - visibleSince < detectionDelay || Time.time < nextAttackTime)
                return;

            bool secondPhase = isHelipadBoss && Health <= maxHealth / 2;
            nextAttackTime = Time.time + attackInterval * (secondPhase ? 0.6f : 1f);
            target.TakeDamage(attackDamage);
        }
    }
}
