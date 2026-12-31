using Stealth.Enemies;
using Stealth.Game;
using Stealth.Player;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

namespace Stealth.Net
{
    /// <summary>
    /// Network twin of <see cref="PlayerController"/>. Health is written by the server, posture, look pitch and name
    /// by the owner; everyone else applies them. Carries the owner's requests (noise, revive, hack, gas) to the server
    /// and the hit feedback back to the owner. The transform itself is synced by the owner's NetworkTransform.
    /// </summary>
    public class PlayerNet : NetworkBehaviour, IPlayerLink, INetSync
    {
        /// <summary>The place in the team (PlayerController.Slot): set as the player spawns, for good.</summary>
        readonly NetworkVariable<byte> m_Slot = new();
        readonly NetworkVariable<byte> m_Traumas = new();
        readonly NetworkVariable<bool> m_Downed = new();
        readonly NetworkVariable<bool> m_InHatch = new();
        readonly NetworkVariable<byte> m_Hatch = new();
        readonly NetworkVariable<bool> m_Flashlight = new();
        readonly NetworkVariable<double> m_Coffee = new();
        readonly NetworkVariable<ushort> m_Loadout = new();
        /// <summary>The double espresso's end (server time) and the gear's flags (PlayerController.GearFlags: the hammer's tired arms).</summary>
        readonly NetworkVariable<double> m_Ram = new();
        readonly NetworkVariable<byte> m_GearFlags = new();
        /// <summary>Knocked out and held (PlayerController.Captive): where, by which robot, at which spot.</summary>
        readonly NetworkVariable<byte> m_Captive = new();
        readonly NetworkVariable<ulong> m_Captor = new();
        readonly NetworkVariable<Vector3> m_CaptiveSpot = new();
        /// <summary>Ailments (PlayerController.Ailments): a net, a stun's end, the muddled head and its end, the ends of the dizziness, of hearing backwards and of the haunted ears (server time).</summary>
        readonly NetworkVariable<bool> m_Netted = new();
        readonly NetworkVariable<double> m_DeafUntil = new();
        readonly NetworkVariable<byte> m_Muddle = new();
        readonly NetworkVariable<double> m_MuddleUntil = new();
        readonly NetworkVariable<double> m_DizzyUntil = new();
        readonly NetworkVariable<double> m_BackwardsUntil = new();
        readonly NetworkVariable<double> m_HauntedUntil = new();
        readonly NetworkVariable<double> m_ColoursUntil = new();
        readonly NetworkVariable<bool> m_Crouching = new(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        readonly NetworkVariable<sbyte> m_LookPitch = new(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        /// <summary>The head's turn off the held body (the ladder, a seat), degrees (PlayerController.LookYaw).</summary>
        readonly NetworkVariable<sbyte> m_LookYaw = new(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        readonly NetworkVariable<byte> m_Gas = new(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        /// <summary>The owner's camera in the body's space and its field of view (PlayerController.ViewOffset/ViewTurn/ViewFov): a knocked-out teammate looks through it.</summary>
        readonly NetworkVariable<Vector3> m_ViewOffset = new(new Vector3(0f, 1.6f, 0f), NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        readonly NetworkVariable<Quaternion> m_ViewTurn = new(Quaternion.identity, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        readonly NetworkVariable<ushort> m_ViewFov = new(700, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        /// <summary>Where the owner stands inside the car, the car's space; zero — not in it (PlayerController.CarSpot).</summary>
        readonly NetworkVariable<Vector3> m_CarSpot = new(default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        /// <summary>What the body is busy with (PlayerController.Pose: a ladder, a terminal, work with the hands) — the rigged human's take.</summary>
        readonly NetworkVariable<byte> m_Pose = new(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        // the safe whose dial the player turns and where it stands (PlayerController.DialPacked): everyone sees the dial turn
        readonly NetworkVariable<int> m_Dial = new(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        // the vault panel the player works and its face (PlayerController.ConsolePacked): everyone sees its toggles, lamps, keys and knob
        readonly NetworkVariable<int> m_Console = new(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        /// <summary>What the player's hands do with which thing (PlayerHandWork.Packed, HandAct): everyone sees the hand on the door, the key, the screw.</summary>
        readonly NetworkVariable<long> m_HandWork = new(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        /// <summary>The person from the character editor (PlayerController.Look, HumanLookRules.Save): purely visual, the owner's word.</summary>
        readonly NetworkVariable<FixedString128Bytes> m_Look = new(default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        readonly NetworkVariable<FixedString32Bytes> m_Name = new(default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        readonly NetworkVariable<FixedString64Bytes> m_Identity = new(default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        PlayerController m_Player;
        NetworkTransform m_Transform;
        string m_PushedName, m_PushedIdentity, m_PushedLook;

        void Awake()
        {
            m_Player = GetComponent<PlayerController>();
            m_Transform = GetComponent<NetworkTransform>();
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer) m_Slot.Value = (byte)(GameNetwork.Instance != null ? GameNetwork.Instance.SlotOf(OwnerClientId) : PlayerController.SlotFor(OwnerClientId));
            m_Player.Slot = m_Slot.Value;
            m_Player.Bind(this, OwnerClientId, IsOwner, IsServer);
            m_Traumas.OnValueChanged += (_, _) => Pull();
            m_Downed.OnValueChanged += (_, _) => Pull();
            m_InHatch.OnValueChanged += (_, _) => Pull();
            m_Hatch.OnValueChanged += (_, _) => Pull();
            m_Flashlight.OnValueChanged += (_, _) => Pull();
            m_Coffee.OnValueChanged += (_, _) => Pull();
            m_Loadout.OnValueChanged += (_, _) => Pull();
            m_Ram.OnValueChanged += (_, _) => Pull();
            m_GearFlags.OnValueChanged += (_, _) => Pull();
            m_Captive.OnValueChanged += (_, _) => Pull();
            m_Captor.OnValueChanged += (_, _) => Pull();
            m_CaptiveSpot.OnValueChanged += (_, _) => Pull();
            m_Netted.OnValueChanged += (_, _) => Pull();
            m_DeafUntil.OnValueChanged += (_, _) => Pull();
            m_Muddle.OnValueChanged += (_, _) => Pull();
            m_MuddleUntil.OnValueChanged += (_, _) => Pull();
            m_DizzyUntil.OnValueChanged += (_, _) => Pull();
            m_BackwardsUntil.OnValueChanged += (_, _) => Pull();
            m_HauntedUntil.OnValueChanged += (_, _) => Pull();
            m_ColoursUntil.OnValueChanged += (_, _) => Pull();
            m_Crouching.OnValueChanged += (_, _) => Pull();
            m_LookPitch.OnValueChanged += (_, _) => Pull();
            m_LookYaw.OnValueChanged += (_, _) => Pull();
            m_Pose.OnValueChanged += (_, _) => Pull();
            m_Dial.OnValueChanged += (_, now) => { if (!IsOwner) m_Player.SafeCracking.ApplyDial(now); };
            m_Console.OnValueChanged += (_, now) => { if (!IsOwner) m_Player.VaultPanels.ApplyConsole(now); };
            m_HandWork.OnValueChanged += (_, now) => { if (!IsOwner) m_Player.HandWork.Apply(now); };
            m_Name.OnValueChanged += (_, _) => Pull();
            m_Look.OnValueChanged += (_, now) => { if (!IsOwner) m_Player.BodyView.ApplyLook(now.ToString()); };
            m_Identity.OnValueChanged += (_, now) => m_Player.Placement.ApplyIdentity(now.ToString());
            m_Gas.OnValueChanged += (_, now) => { if (!IsOwner) m_Player.ApplyGas(now); };
            m_CarSpot.OnValueChanged += (_, now) => { if (!IsOwner) m_Player.ApplyCarSpot(now); };
            m_ViewOffset.OnValueChanged += (_, _) => PullView();
            m_ViewTurn.OnValueChanged += (_, _) => PullView();
            m_ViewFov.OnValueChanged += (_, _) => PullView();
            PullView();
            PushState();
            if (!IsOwner) m_Player.Placement.ApplyIdentity(m_Identity.Value.ToString());
            if (!IsOwner) m_Player.BodyView.ApplyLook(m_Look.Value.ToString());
            if (!IsOwner) m_Player.ApplyCarSpot(m_CarSpot.Value);
            if (!IsOwner) m_Player.SafeCracking.ApplyDial(m_Dial.Value);
            if (!IsOwner) m_Player.VaultPanels.ApplyConsole(m_Console.Value);
            if (!IsOwner) m_Player.HandWork.Apply(m_HandWork.Value);
            Pull();
        }

        public override void OnNetworkDespawn() => m_Player.Unbind();

        static readonly Unity.Profiling.ProfilerMarker s_LateUpdateMark = new("PlayerNet.LateUpdate");
        void LateUpdate()
        {
            using var frameMark = s_LateUpdateMark.Auto();
            if (IsSpawned) PushState();
        }

        public void PushState()
        {
            if (IsServer)
            {
                NetSync.Set(m_Traumas, (byte)m_Player.Traumas);
                NetSync.Set(m_Downed, m_Player.Downed);
                NetSync.Set(m_InHatch, m_Player.InHatch);
                NetSync.Set(m_Hatch, (byte)m_Player.HatchIndex);
                NetSync.Set(m_Flashlight, m_Player.FlashlightOn);
                NetSync.Set(m_Coffee, m_Player.CoffeeUntil);
                NetSync.Set(m_Loadout, m_Player.LoadoutPacked);
                NetSync.Set(m_Ram, m_Player.RamUntil);
                NetSync.Set(m_GearFlags, m_Player.GearFlags);
                NetSync.Set(m_Captive, (byte)m_Player.Captive);
                NetSync.Set(m_Captor, m_Player.CaptorId);
                NetSync.Set(m_CaptiveSpot, m_Player.CaptiveSpot);
                NetSync.Set(m_Netted, m_Player.Netted);
                NetSync.Set(m_DeafUntil, m_Player.DeafUntil);
                NetSync.Set(m_Muddle, (byte)m_Player.Muddled);
                NetSync.Set(m_MuddleUntil, m_Player.MuddledUntil);
                NetSync.Set(m_DizzyUntil, m_Player.DizzyUntil);
                NetSync.Set(m_BackwardsUntil, m_Player.BackwardsUntil);
                NetSync.Set(m_HauntedUntil, m_Player.HauntedUntil);
                NetSync.Set(m_ColoursUntil, m_Player.ColoursUntil);
            }
            if (!IsOwner) return;
            NetSync.Set(m_Crouching, m_Player.Crouching);
            NetSync.Set(m_LookPitch, m_Player.LookPitch);
            NetSync.Set(m_LookYaw, m_Player.LookYaw);
            NetSync.Set(m_Pose, (byte)m_Player.Pose);
            NetSync.Set(m_CarSpot, m_Player.CarSpot);
            NetSync.Set(m_Dial, m_Player.DialPacked);
            NetSync.Set(m_Console, m_Player.ConsolePacked);
            NetSync.Set(m_HandWork, m_Player.HandWork.Packed);
            if (m_PushedLook != m_Player.LookSaved)
            {
                m_PushedLook = m_Player.LookSaved;
                m_Look.Value = new FixedString128Bytes(m_PushedLook);
            }
            NetSync.Set(m_Gas, (byte)Mathf.RoundToInt(Mathf.Clamp01(m_Player.GasShare) * 255f));
            PushView();
            if (m_PushedIdentity != m_Player.Identity)
            {
                m_PushedIdentity = m_Player.Identity;
                m_Identity.Value = new FixedString64Bytes(m_PushedIdentity ?? "");
            }
            if (m_PushedName == m_Player.DisplayName) return;
            m_PushedName = m_Player.DisplayName;
            m_Name.Value = new FixedString32Bytes(m_PushedName);
        }

        /// <summary>
        /// Owner: the camera, when it moved more than the eye can tell (a millimetre, a tenth of a degree) — standing still
        /// sends nothing; walking, the bob goes out every tick.
        /// </summary>
        void PushView()
        {
            var offset = m_Player.ViewOffset;
            var turn = m_Player.ViewTurn;
            if ((offset - m_ViewOffset.Value).sqrMagnitude > 1e-6f) m_ViewOffset.Value = offset;
            if (Quaternion.Angle(turn, m_ViewTurn.Value) > 0.1f) m_ViewTurn.Value = turn;
            NetSync.Set(m_ViewFov, (ushort)Mathf.Clamp(Mathf.RoundToInt(m_Player.ViewFov * 10f), 10, 1790)); // tenths of a degree
        }

        void PullView()
        {
            if (!IsOwner) m_Player.ApplyView(m_ViewOffset.Value, m_ViewTurn.Value, m_ViewFov.Value * 0.1f);
        }

        void Pull()
        {
            if (!IsServer)
            {
                m_Player.ApplyServerState((Trauma)m_Traumas.Value, m_Downed.Value, m_InHatch.Value, m_Hatch.Value, m_Flashlight.Value);
                m_Player.ApplyGear(m_Coffee.Value, m_Loadout.Value, m_Ram.Value, m_GearFlags.Value);
                m_Player.Captivity.ApplyCaptivity((CaptiveKind)m_Captive.Value, m_Captor.Value, m_CaptiveSpot.Value);
                m_Player.Ailments.ApplyAilments(m_Netted.Value, m_DeafUntil.Value, (Muddle)m_Muddle.Value, m_MuddleUntil.Value, m_DizzyUntil.Value, m_BackwardsUntil.Value, m_HauntedUntil.Value, m_ColoursUntil.Value);
            }
            if (!IsOwner) m_Player.ApplyOwnerState(m_Crouching.Value, m_LookPitch.Value, m_Name.Value.ToString(), (BodyPose)m_Pose.Value, m_LookYaw.Value);
        }

        // ------------------------------------------------------------------ IPlayerLink

        public void Teleport(Vector3 position, Quaternion rotation)
        {
            if (m_Transform != null && m_Transform.IsSpawned) m_Transform.Teleport(position, rotation, transform.localScale);
        }

        public void PlaceOwner(Vector3 position, float yaw) => PlaceRpc(position, yaw);

        [Rpc(SendTo.Owner)]
        void PlaceRpc(Vector3 position, float yaw) => m_Player.Placement.PlaceFromServer(position, yaw);

        public void SendNoise(Vector3 position, float radius) => NoiseRpc(position, radius);
        public void SendGasKnockout() => GasKnockoutRpc();
        public void SendRevive(PlayerController target) => ReviveRpc(target.GetComponent<NetworkObject>());
        public void SendBuilt(int seed) => BuiltRpc(seed);

        [Rpc(SendTo.Server)]
        void BuiltRpc(int seed) => m_Player.OnBuiltReport(seed);

        public void SendStruggle() => StruggleRpc();

        [Rpc(SendTo.Server)]
        void StruggleRpc() => m_Player.Ailments.OnStruggleRequest();
        public void SendHack(Detector target) => HackRpc(target.GetComponent<NetworkObject>());
        public void SendRemoteHack(Detector target, int terminal) => RemoteHackRpc(target.GetComponent<NetworkObject>(), terminal);

        [Rpc(SendTo.Server)]
        void RemoteHackRpc(NetworkObjectReference target, int terminal)
        {
            if (target.TryGet(out var obj)) GameManager.Instance?.Hacks.RemoteHackServer(m_Player, terminal, obj.GetComponent<Detector>());
        }
        public void SendHitFeedback(Vector3 awayFromSource) => HitFeedbackRpc(awayFromSource);
        public void SendPing(Vector3 position) => PingRpc(position);
        public void SendHatch(bool hide) => HatchRpc(hide);
        public void SendUseHand() => UseHandRpc();
        public void SendFallHurt() => FallHurtRpc();
        public void SendLoadout(byte cls, byte item, byte radio, bool ready) => LoadoutRpc(cls, item, radio, ready);

        [Rpc(SendTo.Server)]
        void FallHurtRpc() => m_Player.Loadout.OnFallHurtRequest();

        public void SendGear(GearAction action, Detector target, Vector3 point) =>
            GearRpc((byte)action, target != null ? target.GetComponent<NetworkObject>() : default, target != null, point);

        [Rpc(SendTo.Server)]
        void GearRpc(byte action, NetworkObjectReference target, bool hasTarget, Vector3 point) =>
            m_Player.CraftedGear.OnGearRequest((GearAction)action, hasTarget && target.TryGet(out var obj) ? obj.GetComponent<Detector>() : null, point);

        [Rpc(SendTo.Server)]
        void LoadoutRpc(byte cls, byte item, byte radio, bool ready) => m_Player.Loadout.OnLoadoutRequest(cls, item, radio, ready);

        [Rpc(SendTo.Server)]
        void UseHandRpc() => m_Player.Hand.UseHandServer();
        public void SendCheat(Cheat cheat, int arg) => CheatRpc((byte)cheat, arg);
        public void SendUse(Stealth.Level.UseKind kind, int index) => UseRpc((byte)kind, index);
        public void SendGadget() => GadgetRpc();
        public void SendBot(byte command) => BotRpc(command);

        [Rpc(SendTo.Server)]
        void BotRpc(byte command) => GameManager.Instance?.Sewer.BotCommandServer(m_Player, command);

        [Rpc(SendTo.Server)]
        void UseRpc(byte kind, int index) => GameManager.Instance?.Features.UseServer(m_Player, (Stealth.Level.UseKind)kind, index);

        [Rpc(SendTo.Server)]
        void GadgetRpc() => GameManager.Instance?.Features.GadgetServer(m_Player);
        public void SendTerminal(int terminal, Detector steered, float yaw) =>
            TerminalRpc(terminal, steered != null ? steered.GetComponent<NetworkObject>() : default, steered != null, yaw);

        [Rpc(SendTo.Server)]
        void TerminalRpc(int terminal, NetworkObjectReference steered, bool hasSteered, float yaw) =>
            m_Player.Terminals.TerminalServer(terminal, hasSteered && steered.TryGet(out var obj) ? obj.GetComponent<Detector>() : null, yaw);

        [Rpc(SendTo.Server)]
        void CheatRpc(byte cheat, int arg) => m_Player.Cheats.OnCheatRequest((Cheat)cheat, arg);

        [Rpc(SendTo.Server)]
        void HatchRpc(bool hide) => m_Player.Callouts.OnHatchRequest(hide);

        public void SendMark(Detector target) => MarkRpc(target.GetComponent<NetworkObject>());
        public void SendMarkThing(Vector3 point) => MarkThingRpc(point);

        [Rpc(SendTo.Server)]
        void MarkThingRpc(Vector3 point) => m_Player.Terminals.OnMarkThingRequest(point);

        [Rpc(SendTo.Server)]
        void PingRpc(Vector3 position) => m_Player.Terminals.OnPingRequest(position);

        [Rpc(SendTo.Server)]
        void MarkRpc(NetworkObjectReference target)
        {
            if (target.TryGet(out var obj)) m_Player.Terminals.OnMarkRequest(obj.GetComponent<Detector>());
        }

        [Rpc(SendTo.Server)]
        void NoiseRpc(Vector3 position, float radius) => m_Player.Noise.OnNoiseRequest(position, radius);

        [Rpc(SendTo.Server)]
        void GasKnockoutRpc() => m_Player.Vitals.OnGasKnockoutRequest();

        [Rpc(SendTo.Server)]
        void ReviveRpc(NetworkObjectReference target)
        {
            if (target.TryGet(out var obj)) m_Player.Holds.OnReviveRequest(obj.GetComponent<PlayerController>());
        }

        [Rpc(SendTo.Server)]
        void HackRpc(NetworkObjectReference target)
        {
            if (target.TryGet(out var obj)) m_Player.Holds.OnHackRequest(obj.GetComponent<IHackable>());
        }

        [Rpc(SendTo.Owner)]
        void HitFeedbackRpc(Vector3 awayFromSource) => m_Player.OnHitFeedback(awayFromSource);
    }
}
