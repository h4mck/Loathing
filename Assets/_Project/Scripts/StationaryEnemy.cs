using UnityEngine;

namespace Loathing
{
    [DisallowMultipleComponent]
    public sealed class StationaryEnemy : MonoBehaviour
    {
        [SerializeField] private PlayerResources target;
        [SerializeField] private Transform attackOrigin;
        [SerializeField, Min(0.1f)] private float attackRange = 8.4f;
        [SerializeField, Min(0f)] private float detectionDelay = 1f;
        [SerializeField, Min(0.1f)] private float attackInterval = 3.6f;
        [SerializeField, Min(1)] private int attackDamage = 8;
        [SerializeField, Min(1)] private int maxHealth = 100;
        [SerializeField] private Collider bodyHitbox;
        [SerializeField] private Collider headHitbox;

        [SerializeField] private bool isHelipadBoss;
        [SerializeField, Min(1)] private int bossCloseDamage = 20;
        [SerializeField, Min(1)] private int bossRushDamage = 22;

        private const float HelipadHalfWidth = 16f;
        private const float HelipadHeightTolerance = 5f;
        private const float BossMovementRadius = 13f;
        private const float BossCloseRange = 4.3f;
        private const float BossAimTolerance = 1.65f;
        private const float BossAimLockTime = 0.27f;
        private const float BossMoveRadius = 0.66f;
        private const float BossMoveClearance = 0.06f;

        private enum BossAttack { None, Close, Ranged, Rush }
        private BossAttack pendingAttack;
        private CharacterController targetController;
        private Vector3 homePosition, aimedPosition, rushDirection;
        private float attackEndsAt, exposedUntil, nextRushTime, rushDistanceLeft;

        private bool BossExposed => Time.time < exposedUntil;
        private bool BossSecondPhase => Health <= maxHealth / 2;

        private bool IsOnHelipad(Vector3 position)
        {
            Vector3 offset = position - homePosition;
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
            homePosition = transform.position;
            if (isHelipadBoss && target != null)
                targetController = target.GetComponent<CharacterController>();
        }

        private void OnDisable()
        {
            visibleSince = -1f;
            pendingAttack = BossAttack.None;
            rushDistanceLeft = 0f;
            exposedUntil = 0f;
        }

        public bool IsHitbox(Collider hitbox)
        {
            return hitbox != null && (hitbox == bodyHitbox || hitbox == headHitbox);
        }

        public void TakeHit(Collider hitbox, int bodyDamage, PlayerResources attacker = null,
            bool aggressive = false, bool instantHeadshot = true, bool melee = false)
        {
            if (Health == 0 || !IsHitbox(hitbox))
                return;

            if (isHelipadBoss && (attacker == null || !IsOnHelipad(attacker.transform.position)))
                return;

            bool headshot = instantHeadshot && hitbox == headHitbox;
            int damage = bodyDamage;
            if (isHelipadBoss)
            {
                if (melee)
                    damage = Mathf.Min(damage, 60);
                float multiplier = BossExposed ? (headshot ? 1.5f : 1f) : 0.45f;
                damage = Mathf.Max(1, Mathf.RoundToInt(damage * multiplier));
            }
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
            GUI.color = BossSecondPhase
                ? new Color(1f, 0.43f, 0.16f) : new Color(0.75f, 0.15f, 0.23f);
            GUI.DrawTexture(new Rect(left + 8f, 42f,
                (width - 16f) * Health / maxHealth, 9f), Texture2D.whiteTexture);
            GUI.color = previousColor;
            bool tracking = Time.time < attackEndsAt - BossAimLockTime;
            string warning = pendingAttack switch
            {
                BossAttack.Close => "SWEEP - STEP BACK",
                BossAttack.Ranged => tracking ? "SHOT - TRACKING" : "SHOT - DODGE NOW",
                BossAttack.Rush => tracking ? "CHARGE - WINDUP" : "CHARGE - DODGE SIDEWAYS",
                _ => BossExposed ? "ARMOR OPEN" : null
            };
            if (warning != null)
                GUI.Box(new Rect(left, 64f, width, 25f), warning);
        }

        private void Update()
        {
            if (isHelipadBoss)
            {
                UpdateBoss();
                return;
            }

            // Обнаружение требует непрерывной видимости, в том числе между атаками.
            if (target == null || target.IsDefeated || attackOrigin == null)
            {
                visibleSince = -1f;
                return;
            }

            Vector3 origin = attackOrigin.position;
            Vector3 targetPosition = target.transform.position;
            if (Vector3.Distance(origin, targetPosition) > attackRange)
            {
                visibleSince = -1f;
                return;
            }

            // Зоны попадания являются триггерами. Для обзора учитываем твёрдые препятствия.
            if (!HasLineOfSight(origin, targetPosition))
            {
                visibleSince = -1f;
                return;
            }

            if (visibleSince < 0f)
                visibleSince = Time.time;

            if (Time.time - visibleSince < detectionDelay || Time.time < nextAttackTime)
                return;

            nextAttackTime = Time.time + attackInterval;
            target.TakeDamage(attackDamage);
        }

        private bool HasLineOfSight(Vector3 origin, Vector3 targetPosition)
        {
            return !Physics.Linecast(origin, targetPosition, out RaycastHit hit,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                || hit.collider.GetComponentInParent<PlayerResources>() == target;
        }

        private void UpdateBoss()
        {
            if (target == null || target.IsDefeated || attackOrigin == null || !IsOnHelipad(target.transform.position))
            {
                pendingAttack = BossAttack.None;
                visibleSince = -1f;
                rushDistanceLeft = 0f;
                exposedUntil = 0f;
                return;
            }

            Vector3 targetPosition = target.transform.position;
            float distance = Vector3.Distance(transform.position, targetPosition);
            bool visible = distance <= attackRange && HasLineOfSight(attackOrigin.position, targetPosition);

            if (pendingAttack != BossAttack.None)
            {
                UpdateBossAttack(targetPosition, distance, visible);
                return;
            }

            if (!visible)
                visibleSince = -1f;
            else if (visibleSince < 0f)
                visibleSince = Time.time;

            Vector3 direction = Vector3.ProjectOnPlane(targetPosition - transform.position, Vector3.up);
            if (direction.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation,
                    Quaternion.LookRotation(direction), 240f * Time.deltaTime);

            if (Time.time >= nextAttackTime && visibleSince >= 0f && Time.time - visibleSince >= detectionDelay)
            {
                pendingAttack = distance <= BossCloseRange ? BossAttack.Close
                    : distance >= 5.5f && Time.time >= nextRushTime ? BossAttack.Rush : BossAttack.Ranged;
                attackEndsAt = Time.time + (pendingAttack == BossAttack.Close ? 0.85f : 0.75f);
                aimedPosition = PredictPlayerPosition(targetPosition, BossAimLockTime);
                return;
            }

            if (!BossExposed && direction.magnitude > 2.4f)
            {
                Vector3 movement = Vector3.ClampMagnitude(direction - direction.normalized * 2.4f,
                    (BossSecondPhase ? 6.2f : 4.8f) * Time.deltaTime);
                if (!TryMoveBoss(movement, out Vector3 wallNormal) && wallNormal != Vector3.zero)
                    TryMoveBoss(Vector3.ProjectOnPlane(movement, wallNormal), out _);
            }
        }

        private Vector3 PredictPlayerPosition(Vector3 position, float leadTime)
        {
            if (targetController == null)
                return position;

            Vector3 velocity = Vector3.ProjectOnPlane(targetController.velocity, Vector3.up);
            return position + Vector3.ClampMagnitude(velocity, 9.5f) * leadTime;
        }

        private void UpdateBossAttack(Vector3 targetPosition, float distance, bool visible)
        {
            if (Time.time < attackEndsAt)
            {
                if (visible && pendingAttack != BossAttack.Close && Time.time < attackEndsAt - BossAimLockTime)
                    aimedPosition = PredictPlayerPosition(targetPosition,
                        pendingAttack == BossAttack.Rush ? 0.45f : attackEndsAt - Time.time);
                return;
            }

            if (pendingAttack == BossAttack.Rush)
            {
                UpdateBossRush(targetPosition);
                return;
            }

            bool close = pendingAttack == BossAttack.Close;
            if (visible && (close ? distance <= BossCloseRange
                : Vector3.Distance(aimedPosition, targetPosition) <= BossAimTolerance))
                target.TakeDamage(close ? bossCloseDamage : attackDamage);

            FinishBossAttack(close ? 0.75f : 0.55f);
        }

        private void UpdateBossRush(Vector3 targetPosition)
        {
            if (rushDistanceLeft <= 0f)
            {
                rushDirection = Vector3.ProjectOnPlane(aimedPosition - transform.position, Vector3.up).normalized;
                if (rushDirection != Vector3.zero)
                    transform.rotation = Quaternion.LookRotation(rushDirection);
                rushDistanceLeft = BossSecondPhase ? 15.5f : 14f;
                nextRushTime = Time.time + (BossSecondPhase ? 2.9f : 3.8f);
            }

            float step = Mathf.Min(rushDistanceLeft, (BossSecondPhase ? 23f : 21f) * Time.deltaTime);
            bool movedFullStep = TryMoveBoss(rushDirection * step, out _);
            rushDistanceLeft -= step;

            Vector3 contactHeight = transform.position + Vector3.up * 0.9f;
            bool hit = Vector3.Distance(contactHeight, targetPosition) <= 1.7f
                && HasLineOfSight(contactHeight, targetPosition);
            if (hit)
                target.TakeDamage(bossRushDamage);

            if (hit || !movedFullStep || rushDistanceLeft <= 0f)
                FinishBossAttack(1.05f);
        }

        private void FinishBossAttack(float recovery)
        {
            pendingAttack = BossAttack.None;
            rushDistanceLeft = 0f;
            exposedUntil = Time.time + recovery;
            nextAttackTime = Time.time + Mathf.Max(recovery, attackInterval * (BossSecondPhase ? 0.7f : 1f));
        }

        private bool TryMoveBoss(Vector3 movement, out Vector3 wallNormal)
        {
            wallNormal = Vector3.zero;
            float requestedDistance = movement.magnitude;
            if (requestedDistance <= 0.0001f)
                return false;

            Vector3 offset = transform.position + movement - homePosition;
            Vector3 boundedMovement = homePosition + Vector3.ClampMagnitude(offset, BossMovementRadius) - transform.position;
            float distance = boundedMovement.magnitude;
            if (distance <= 0.0001f)
                return false;

            Vector3 moveDirection = boundedMovement / distance;
            if (Physics.SphereCast(transform.position + Vector3.up * 0.9f, BossMoveRadius, moveDirection,
                out RaycastHit hit, distance + BossMoveClearance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                wallNormal = Vector3.ProjectOnPlane(hit.normal, Vector3.up).normalized;
                distance = Mathf.Min(distance, Mathf.Max(0f, hit.distance - BossMoveClearance));
            }

            transform.position += moveDirection * distance;
            return distance >= requestedDistance - 0.0001f;
        }
    }
}
