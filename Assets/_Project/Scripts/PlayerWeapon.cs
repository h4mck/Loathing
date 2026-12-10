using UnityEngine;

namespace Loathing
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerResources))]
    public sealed class PlayerWeapon : MonoBehaviour
    {
        [SerializeField, Min(0.1f)] private float shotRange = 100f;
        [SerializeField, Min(1)] private int bodyDamage = 34;
        [SerializeField, Range(1f, 179f)] private float aimFieldOfView = 42f;
        [SerializeField] private AudioClip shotSound;
        [SerializeField] private AudioClip surfaceSound;
        [SerializeField] private AudioClip enemyHitSound;
        [SerializeField] private AudioClip enemyKilledSound;
        [SerializeField] private ParticleSystem impactEffect;

        [SerializeField, Min(0.1f)] private float knifeRange = 2f;
        [SerializeField, Min(1)] private int knifeDamage = 100;
        [SerializeField, Min(0.1f)] private float knifeCooldown = 0.45f;

        private const float ParkourWindow = 2.5f;
        private float lastParkourTime = float.NegativeInfinity;
        private float lastKnifeTime = float.NegativeInfinity;
        private float rewardMessageUntil;
        private string rewardMessage;
        private PlayerResources resources;
        private AudioSource weaponAudio;
        private bool aiming;

        public bool IsAiming => aiming && CanUseWeapon;
        private bool CanUseWeapon => isActiveAndEnabled && !resources.IsDefeated
            && Cursor.lockState == CursorLockMode.Locked;

        private void Awake()
        {
            resources = GetComponent<PlayerResources>();
            // Отдельный источник позволяет звукам боя и шагов звучать одновременно.
            weaponAudio = gameObject.AddComponent<AudioSource>();
            weaponAudio.playOnAwake = false;
            weaponAudio.spatialBlend = 0f;
            weaponAudio.volume = 0.6f;
        }

        private void OnDisable()
        {
            aiming = false;
        }

        public void SetAiming(bool active)
        {
            aiming = active && CanUseWeapon;
        }

        public float GetTargetFieldOfView(float normalFieldOfView)
        {
            return IsAiming ? Mathf.Min(aimFieldOfView, normalFieldOfView) : normalFieldOfView;
        }

        public void TryFire(Camera camera)
        {
            // Патрон списывается до проверки попадания, поэтому промах тоже стоит один патрон.
            if (!CanUseWeapon || camera == null || !resources.TrySpendAmmo())
                return;

            PlaySound(shotSound);
            ResolveAttack(camera, shotRange, bodyDamage, false);
        }

        public void RecordParkour()
        {
            lastParkourTime = Time.time;
        }

        public void TryKnife(Camera camera)
        {
            if (!CanUseWeapon || camera == null || Time.time - lastKnifeTime < knifeCooldown)
                return;

            lastKnifeTime = Time.time;
            ResolveAttack(camera, knifeRange, knifeDamage, true);
        }

        private void ResolveAttack(Camera camera, float range, int damage, bool knife)
        {
            Ray ray = camera.ViewportPointToRay(new Vector3(0.5f, 0.5f));
            RaycastHit[] hits = Physics.RaycastAll(camera.transform.position, ray.direction, range,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);

            // RaycastAll не гарантирует порядок. Ищем ближайшую стену или зону противника.
            float nearestDistance = float.PositiveInfinity;
            StationaryEnemy enemy = null;
            Collider hitbox = null;
            RaycastHit nearestHit = default;
            foreach (RaycastHit hit in hits)
            {
                Collider collider = hit.collider;
                if (hit.distance >= nearestDistance || collider.transform.IsChildOf(transform))
                    continue;

                StationaryEnemy candidate = collider.GetComponentInParent<StationaryEnemy>();
                bool isEnemyHitbox = candidate != null && candidate.IsHitbox(collider);
                if (collider.isTrigger && !isEnemyHitbox)
                    continue;

                nearestDistance = hit.distance;
                enemy = isEnemyHitbox ? candidate : null;
                hitbox = collider;
                nearestHit = hit;
            }

            if (enemy != null)
            {
                bool aggressive = knife || Time.time - lastParkourTime <= ParkourWindow;
                int healthBefore = resources.Health;
                int ammoBefore = resources.Ammo;
                enemy.TakeHit(hitbox, damage, resources, aggressive, instantHeadshot: !knife, melee: knife);
                if (enemy.Health == 0)
                {
                    string kind = aggressive ? "Aggressive elimination" : "Elimination";
                    rewardMessage = $"{kind}  |  +{resources.Health - healthBefore} HP"
                        + $"  +{resources.Ammo - ammoBefore} AMMO";
                    rewardMessageUntil = Time.time + 2.5f;
                }
                PlaySound(enemy.Health == 0 ? enemyKilledSound : enemyHitSound);
            }
            else if (hitbox != null)
            {
                PlaySound(surfaceSound);
            }

            // Эффект живёт отдельно от врага и завершится даже после его отключения.
            if (hitbox != null && impactEffect != null)
                Instantiate(impactEffect, nearestHit.point + nearestHit.normal * 0.02f,
                    Quaternion.LookRotation(nearestHit.normal));
        }

        private void PlaySound(AudioClip clip)
        {
            if (clip != null)
                weaponAudio.PlayOneShot(clip);
        }

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || !CanUseWeapon)
                return;

            // При приближении уменьшаем зазор между линиями прицела.
            float x = Screen.width * 0.5f;
            float y = Screen.height * 0.5f;
            float gap = IsAiming ? 3f : 6f;
            const float length = 7f;
            const float thickness = 2f;
            Color originalColor = GUI.color;
            if (Time.time < rewardMessageUntil)
                GUI.Label(new Rect(24f, 24f, 420f, 24f), rewardMessage);
            GUI.Label(new Rect(Screen.width - 102f, Screen.height - 42f, 90f, 24f), "F  Knife");
            DrawKnifeSwing(x);

            DrawCrosshairLine(new Rect(x - gap - length, y - thickness * 0.5f, length, thickness));
            DrawCrosshairLine(new Rect(x + gap, y - thickness * 0.5f, length, thickness));
            DrawCrosshairLine(new Rect(x - thickness * 0.5f, y - gap - length, thickness, length));
            DrawCrosshairLine(new Rect(x - thickness * 0.5f, y + gap, thickness, length));

            GUI.color = originalColor;
        }

        private void DrawKnifeSwing(float x)
        {
            float progress = (Time.time - lastKnifeTime) / 0.28f;
            if (progress >= 1f)
                return;

            var pivot = new Vector2(x + Screen.width * 0.15f, Screen.height - 28f);
            Matrix4x4 previousMatrix = GUI.matrix;
            GUIUtility.RotateAroundPivot(Mathf.Lerp(72f, -50f, progress), pivot);
            GUI.color = new Color(0.23f, 0.2f, 0.18f);
            GUI.DrawTexture(new Rect(pivot.x - 6f, pivot.y - 38f, 12f, 48f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(pivot.x - 14f, pivot.y - 43f, 28f, 6f), Texture2D.whiteTexture);
            GUI.color = new Color(0.78f, 0.83f, 0.88f);
            GUI.DrawTexture(new Rect(pivot.x - 5f, pivot.y - 103f, 10f, 60f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(pivot.x - 2f, pivot.y - 110f, 7f, 7f), Texture2D.whiteTexture);
            GUI.matrix = previousMatrix;
        }

        private static void DrawCrosshairLine(Rect line)
        {
            GUI.color = Color.black;
            GUI.DrawTexture(new Rect(line.x - 1f, line.y - 1f, line.width + 2f, line.height + 2f),
                Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.DrawTexture(line, Texture2D.whiteTexture);
        }
    }
}
