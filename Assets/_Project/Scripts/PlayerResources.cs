using System;
using UnityEngine;

namespace Loathing
{
    [DisallowMultipleComponent]
    public sealed class PlayerResources : MonoBehaviour
    {
        // Настройки баланса для объекта Player в Inspector.
        [SerializeField, Min(1)] private int maxHealth = 100;
        [SerializeField, Min(0)] private int maxAmmo = 90;
        [SerializeField, Min(0)] private int startingAmmo = 48;

        // Остальные компоненты читают значения, а меняют их через методы ниже.
        public int MaxHealth => Mathf.Max(1, maxHealth);
        public int MaxAmmo => Mathf.Max(0, maxAmmo);
        public int Health { get; private set; }
        public int Ammo { get; private set; }
        public bool IsDefeated => Health == 0;

        // HUD сможет прочитать обновлённые значения после любого изменения.
        public event Action ResourcesChanged;

        // Контрольная точка сможет обработать переход игрока к нулю HP.
        public event Action Defeated;

        private void Awake()
        {
            // Попытка начинается с полным здоровьем и заданным запасом патронов.
            Health = MaxHealth;
            Ammo = Mathf.Clamp(startingAmmo, 0, MaxAmmo);
        }

        public void TakeDamage(int amount)
        {
            if (amount <= 0 || IsDefeated)
                return;

            Health = Mathf.Max(0, Health - amount);
            ResourcesChanged?.Invoke();

            // Дальнейшие вызовы TakeDamage при нулевом HP завершатся сразу.
            if (IsDefeated)
                Defeated?.Invoke();
        }

        public bool TrySpendAmmo()
        {
            // Успешное списание разрешает боевой системе выполнить выстрел.
            if (IsDefeated || Ammo == 0)
                return false;

            Ammo--;
            ResourcesChanged?.Invoke();
            return true;
        }

        public void GrantEliminationReward()
        {
            // Выбор награды за устранение находится здесь. Сюда подключается условие агрессии.
            const int healthReward = 3;
            const int ammoReward = 2;
            RestoreResources(healthReward, ammoReward);
        }

        public void RestoreResources(int healthAmount, int ammoAmount)
        {
            if (IsDefeated)
                return;

            // Прибавляем только то, что помещается в запас каждого ресурса.
            int healthToRestore = Mathf.Clamp(healthAmount, 0, MaxHealth - Health);
            int ammoToRestore = Mathf.Clamp(ammoAmount, 0, MaxAmmo - Ammo);
            if (healthToRestore == 0 && ammoToRestore == 0)
                return;

            Health += healthToRestore;
            Ammo += ammoToRestore;
            ResourcesChanged?.Invoke();
        }
    }
}
