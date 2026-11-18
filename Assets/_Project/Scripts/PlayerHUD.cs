using UnityEngine;
using UnityEngine.UI;

namespace Loathing
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerResources))]
    public sealed class PlayerHUD : MonoBehaviour
    {
        [SerializeField] private Text healthText;
        [SerializeField] private Text ammoText;

        private PlayerResources resources;

        private void Awake()
        {
            resources = GetComponent<PlayerResources>();
        }

        private void OnEnable()
        {
            resources.ResourcesChanged += Refresh;
        }

        private void Start()
        {
            // Все компоненты успевают выполнить Awake перед первым отображением.
            Refresh();
        }

        private void OnDisable()
        {
            resources.ResourcesChanged -= Refresh;
        }

        private void Refresh()
        {
            healthText.text = $"HP {resources.Health} / {resources.MaxHealth}";
            healthText.color = resources.Health <= 25 ? Color.red : Color.white;
            ammoText.text = $"AMMO {resources.Ammo} / {resources.MaxAmmo}";
            ammoText.color = resources.Ammo == 0 ? Color.red : Color.white;
        }
    }
}
