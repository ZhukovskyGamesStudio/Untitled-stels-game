namespace Stealth.Level
{
    /// <summary>
    /// A used thing that looks as the house's state has it (a switch, a grate, a crate's lid): it shows the state as it is
    /// set up and each time its own <see cref="Key"/> of the state changes — it has no Update to ask with, and hears nothing
    /// of the rest of the house.
    /// </summary>
    public abstract class StateInteractable : Interactable
    {
        KeyWatch m_Watch;

        /// <summary>The key of the house's state it shows (<see cref="OpenKeys"/>), once it is set up.</summary>
        protected abstract int Key { get; }

        protected override void OnEnable()
        {
            base.OnEnable();
            Look(); // (switched on again: whatever changed meanwhile)
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            m_Watch?.Stop();
        }

        protected override void OnConfigured() => Look();

        void Look()
        {
            if (Index < 0) return;
            (m_Watch ??= new KeyWatch(this, Follow)).Set(Key);
            Follow();
        }

        /// <summary>Shows the state (set up already). The first time silently, after that with the sound of what changed.</summary>
        protected abstract void Follow();
    }
}
