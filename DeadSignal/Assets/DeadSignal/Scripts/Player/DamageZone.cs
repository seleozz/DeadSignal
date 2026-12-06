using UnityEngine;

namespace DeadSignal
{
    /// <summary>
    /// Зона урона (триггер): колючки, костёр, атака монстра и т.п.
    /// Повесь на объект с Collider (Is Trigger). Удобно и для проверки ХП.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public sealed class DamageZone : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float damageOnEnter = 10f;
        [SerializeField, Min(0f)] private float damagePerSecond;

        private void Reset() => GetComponent<Collider>().isTrigger = true;

        private void OnTriggerEnter(Collider other)
        {
            if (damageOnEnter > 0f && other.TryGetComponent(out IDamageable target))
                target.TakeDamage(damageOnEnter, gameObject);
        }

        private const float TickInterval = 0.5f;
        private float nextTick;

        private void OnTriggerStay(Collider other)
        {
            // Урон тиками раз в полсекунды (короче — съест неуязвимость после удара).
            if (damagePerSecond <= 0f || Time.time < nextTick || !other.TryGetComponent(out IDamageable target)) return;
            nextTick = Time.time + TickInterval;
            target.TakeDamage(damagePerSecond * TickInterval, gameObject);
        }
    }
}
