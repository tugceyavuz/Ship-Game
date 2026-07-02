using Unity.Netcode;

namespace GameMP.AI
{
    /// <summary>
    /// Implemented by anything that can take damage on the server side (AI crew, guards, player, etc.).
    /// </summary>
    public interface IDamageable
    {
        void ApplyDamage(float amount, ulong instigatorClientId);
    }

    /// <summary>
    /// Common interface so the health bar UI can attach generically to any entity
    /// (player, AIGuard, AICrew, AIShip). A NetworkVariable&lt;float&gt; cannot be exposed
    /// directly through an interface, so this uses CurrentHealth/MaxHealth/IsDead properties
    /// and an OnHealthChanged event instead. Every class that owns health fires this event
    /// whenever its own NetworkVariable&lt;float&gt; changes (on clients too, since each
    /// NetworkVariable syncs automatically and triggers the OnValueChanged callback there).
    /// </summary>
    public interface IHealth
    {
        float CurrentHealth { get; }
        float MaxHealth { get; }
        bool IsDead { get; }

        /// <summary>Fired with (current, max) whenever health changes. The UI listens to this.</summary>
        event System.Action<float, float> OnHealthChanged;
    }
}
