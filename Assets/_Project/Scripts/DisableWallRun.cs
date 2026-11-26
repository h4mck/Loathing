using UnityEngine;

namespace Loathing
{
    // Запрещает бег по коллайдерам этого объекта и его дочерних объектов.
    [DisallowMultipleComponent]
    [AddComponentMenu("Loathing/Disable Wall Run")]
    public sealed class DisableWallRun : MonoBehaviour
    {
    }
}
