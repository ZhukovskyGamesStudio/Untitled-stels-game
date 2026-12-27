using Stealth.Configs;
using Stealth.Game;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// Base for robots / devices with their own movement and a suspicion meter instead of a navmesh brain
    /// (camera, turret, spider, vacuum, lidar, PIR, live floor).
    /// Subclasses sense in <see cref="TickServer"/> through <see cref="Notice"/> / <see cref="Decay"/> / <see cref="Trip"/>
    /// and react in <see cref="OnDetected"/> (default: building-wide alarm).
    /// </summary>
    public abstract class SecurityDevice : Detector
    {
        // what it takes from the run (null with no game)
        static IAlarm Alarm => Run.Alarm;
        static bool InRun => Run.Active;

        /// <summary>The device's tuning (alarm, forgetting) — the typed Profile field of the subclass.</summary>
        protected abstract DeviceProfile Device { get; }
        public override DetectorProfile ProfileBase => Device;

        DeviceDefinition m_Definition;

        /// <summary>
        /// A device made of parts (<see cref="DeviceParts"/>): its definition, then its behaviour and body. Called as the
        /// parts are put together, before anything wakes.
        /// </summary>
        internal void UseParts(DeviceDefinition definition, DeviceBody body)
        {
            m_Definition = definition;
            UseBehaviour(definition.Behaviour);
            UseBody(body);
        }

        /// <summary>The config its definition names: the subclass keeps it in its typed Profile field.</summary>
        protected virtual void UseBehaviour(DeviceProfile behaviour) { }

        /// <summary>The body put under the shell: a subclass takes the parts it moves (heads, necks…) from it.</summary>
        protected virtual void UseBody(DeviceBody body) { }

        /// <summary>A device made of parts: its definition's side; any other: by its kind.</summary>
        public override Stealth.Level.Faction Faction => m_Definition != null ? m_Definition.Faction : base.Faction;

        /// <summary>How it sounds (null for a device not made of parts).</summary>
        public DeviceSoundSet Sounds => m_Definition != null ? m_Definition.Sounds : null;

        /// <summary>0 idle, 1 noticing, 2 detected (replicated, drives the status colour).</summary>
        public byte Alert => Mode;

        protected readonly SuspicionMeter Meter = new();
        protected IIntruder Suspect { get; private set; }

        protected virtual Color IdleColor => SecurityPalette.Calm;
        protected override Color StatusColor => SecurityPalette.ForAlert(Alert, IdleColor);
        protected override bool AtEase => Alert == 0;

        protected override void OnSpawned()
        {
            Meter.AlarmCooldown = Device.AlarmCooldown;
            if (IsServer && Device.Hearing > 0f) NoiseSystem.OnVoice.Listen(OnVoice);
            m_Fitted.Value = HouseStands;
            OnDeviceSpawned();
        }

        protected override void OnDespawned() => NoiseSystem.OnVoice.Unlisten(OnVoice);

        protected virtual void OnDeviceSpawned() { }

        /// <summary>It took its room from the house that stands here now.</summary>
        readonly Scoped<bool> m_Fitted = new(Scope.House);

        /// <summary>The house stands whole on this peer, dressed and merged.</summary>
        static bool HouseStands => Stealth.Level.ActiveLevel.Ready && Stealth.Level.PropBatches.Complete;

        /// <summary>
        /// The house came to stand after the device did: the server sends its robots at once, a client builds its house over many
        /// frames, so there <see cref="OnDeviceSpawned"/> finds no layout (or the last house's). What a device takes
        /// from the layout for every peer to see it takes (again) here.
        /// </summary>
        protected virtual void OnHouseStands() { }

        /// <summary>Every peer, each frame: once a house, as soon as it stands (<see cref="OnHouseStands"/>).</summary>
        internal void MeetHouse(bool stands)
        {
            if (!stands || m_Fitted.Value) return;
            m_Fitted.Value = true;
            OnHouseStands();
        }

        /// <summary>Runs on every peer (visuals, deterministic motion from the shared clock).</summary>
        protected virtual void TickLocal() { }

        /// <summary>Server: sensing and decisions.</summary>
        protected abstract void TickServer();

        protected virtual void OnDetected(IIntruder p) => RaiseAlarm(p.Position);

        protected override void OnHackedServer()
        {
            Meter.Clear();
            SetMode(0);
        }

        static readonly Unity.Profiling.ProfilerMarker s_UpdateMark = new("SecurityDevice.Update");

        /// <summary>This kind's own marker inside <c>SecurityDevice.Update</c> (each kind names its own).</summary>
        protected abstract Unity.Profiling.ProfilerMarker TickMark { get; }
        void Update()
        {
            using var frameMark = s_UpdateMark.Auto();
            if (!IsSpawned) return;
            MeetHouse(HouseStands);
            using var kindMark = TickMark.Auto(); // (the live log's line per kind of device: which of them costs)
            FollowTheEye();
            TickLocal();
            if (!IsServer) return;
            UpdateHackServer();
            if (SensorsActive) TickServer();
            else Decay(Mathf.Max(1f, Device.ForgetRate));
            byte alert = IsHacked ? (byte)0 : AlertNow(Time.time);
            SetMode(alert);
            if (!IsHacked) ReportAwarenessServer(AwarenessNow(Time.time), Suspect);
        }

        /// <summary>Server: the alert shown now, 0 idle / 1 noticing / 2 detected (a device with a sequence of its own — the motion sensor — says its own).</summary>
        protected virtual byte AlertNow(float now) => Meter.AlertLevel(now);

        /// <summary>Server: the suspicion shown over it now for <see cref="Suspect"/>.</summary>
        protected virtual float AwarenessNow(float now) => Meter.Awareness(now);

        /// <summary>Server: whom the suspicion shown over it is about (null: nobody — a robot it watches is no one's business).</summary>
        protected void SetSuspect(IIntruder p) => Suspect = p;

        /// <summary>
        /// Server: a player's voice in the chat (NoiseSystem.OnVoice) — a device with a microphone (<see cref="DeviceProfile.Hearing"/>)
        /// grows suspicious of the player who made it, as loud as it reaches it through walls and doors.
        /// </summary>
        void OnVoice(Vector3 position, float radius, ulong source)
        {
            if (!SensorsActive || Device == null || Device.Hearing <= 0f) return;
            var player = PlayerController.Find(source);
            if (player == null || player.IsDown) return;
            float hearing = radius * Device.Hearing;
            var from = position + Vector3.up * Perception.EarHeight;
            var ear = transform.position;
            float distance = Vector3.Distance(from, ear);
            if (distance >= hearing) return;
            var settings = Tuning.Perception.Hearing;
            float loudness = SensorMath.Loudness(distance, hearing, Perception.SoundTransmission(from, ear, settings) * SoundMufflers.Through(from, ear));
            if (loudness < settings.MinLoudness) return;
            Suspect = player;
            if (Meter.Notice(loudness * Device.NoiseSuspicion, 1f, Time.time)) OnDetected(player);
        }

        /// <summary>Accumulate suspicion of a player; at 1 the device detects them.</summary>
        protected void Notice(IIntruder p, float ratePerSecond)
        {
            Suspect = p;
            if (Meter.Notice(ratePerSecond, Time.deltaTime, Time.time)) OnDetected(p);
        }

        protected void Decay(float ratePerSecond) => Meter.Decay(ratePerSecond, Time.deltaTime);

        /// <summary>Nobody in sight: forget at the configured rate.</summary>
        protected void Forget() => Decay(Device.ForgetRate);

        /// <summary>Instant detection (a live floor, beams).</summary>
        protected void Trip(IIntruder p)
        {
            Suspect = p;
            if (Meter.Trip(Time.time)) OnDetected(p);
        }

        protected void RaiseAlarm(Vector3 at)
        {
            if (Faction == Stealth.Level.Faction.Renegade) return; // on its own: it calls nobody
            if (InRun) Alarm.RaiseAlarmServer(at);
        }
    }
}
