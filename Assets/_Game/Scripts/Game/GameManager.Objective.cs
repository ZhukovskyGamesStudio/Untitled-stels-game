using System.Linq;
using Stealth.Configs;
using Stealth.Enemies;
using Stealth.Items;
using Stealth.Level;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Game
{
    /// <summary>
    /// The house's main job on the server (<see cref="HouseFeatures.PlanObjective"/>), optional: the vault — its treasure,
    /// its three lock panels (solved by players, each reported once), its door opening when all three are; the hostage —
    /// the guard who carries the cage's key, the cage opened with it and the reward left behind. Nothing of it counts
    /// towards the house's quota.
    /// </summary>
    public partial class GameManager
    {

        /// <summary>How long the hostage's pointing marks the guard with the key, seconds.</summary>
        const float KeyCarrierMark = 90f;

        /// <summary>Where the job stands, for the task list (every peer: from the replicated keys and the layout).</summary>
        public UI.ObjectiveState ObjectiveStage
        {
            get
            {
                var l = ActiveLevel.Layout;
                if (l == null) return default;
                return new UI.ObjectiveState
                {
                    Kind = l.Objective,
                    Found = l.Objective == ObjectiveKind.Vault ? IsOpened(OpenKeys.Stage(JobStage.VaultFound)) || VaultSolved > 0 : IsOpened(OpenKeys.Stage(JobStage.CageFound)),
                    Solved = VaultSolved,
                    Locks = l.VaultConsoles.Count,
                    KeyHeld = IsOpened(OpenKeys.Stage(JobStage.CageKeyHeld)),
                    Done = ObjectiveDone,
                };
            }
        }

        ObjectiveSettings Objectives => Tuning.Items.Objectives;

        /// <summary>How many of the vault's lock panels the team has solved (0 when the house has no vault).</summary>
        public int VaultSolved
        {
            get
            {
                var l = ActiveLevel.Layout;
                if (l == null || l.Objective != ObjectiveKind.Vault) return 0;
                int n = 0;
                for (int i = 0; i < l.VaultConsoles.Count; i++) if (IsOpened(OpenKeys.Console(i))) n++;
                return n;
            }
        }

        /// <summary>The job is done: the vault opened, the hostage freed.</summary>
        public bool ObjectiveDone
        {
            get
            {
                var l = ActiveLevel.Layout;
                if (l == null) return false;
                return l.Objective switch
                {
                    ObjectiveKind.Vault => IsOpened(OpenKeys.Stage(JobStage.VaultEntered)),
                    ObjectiveKind.Hostage => l.Cage >= 0 && IsOpened(OpenKeys.CageOpen(l.Cage)),
                    _ => false,
                };
            }
        }


        /// <summary>Server: the vault's treasure (not part of the quota: the job is optional); the cage's key if no robot carries it.</summary>
        void SpawnObjective(LevelLayout l)
        {
            if (l.Objective == ObjectiveKind.Hostage && l.KeyCarrier < 0)
                SpawnItemServer(ItemCatalog.CageKey, 4, l.CageKeySpot + Vector3.up * 0.05f, 0f); // no robot to carry it
            if (l.Objective != ObjectiveKind.Vault) return;
            var s = Objectives;
            var rng = new System.Random(LevelRandom.Mix(l.Seed, Salt.VaultTreasure, 2));
            for (int i = 0; i < Mathf.Min(s.VaultTreasure, l.VaultTreasure.Count); i++)
            {
                byte shape = ItemCatalog.LootShape(rng);
                byte color = (byte)Mathf.Clamp(s.TreasureColors[rng.Next(s.TreasureColors.Length)], 0, ItemCatalog.Colors.Length - 1);
                float yaw = rng.Next(4) * 90f;
                // on a shelf: its long side along it (a turn more or less of a half: the same lie)
                if (i < l.VaultTreasureYaw.Count) yaw = l.VaultTreasureYaw[i] + (yaw >= 180f ? 180f : 0f);
                SpawnItemServer(shape, color, l.VaultTreasure[i] + Vector3.up * 0.03f, yaw);
            }
        }

        /// <summary>Server: the guard spawned as <see cref="LevelLayout.KeyCarrier"/> carries the cage's key on his back.</summary>
        void GiveCageKey(LevelLayout l, int spawn, GameObject robot)
        {
            if (l.Objective != ObjectiveKind.Hostage || spawn != l.KeyCarrier || robot == null) return;
            if (robot.TryGetComponent<RobotController>(out var rc)) rc.CarryServer(ItemCatalog.CageKey, 4);
        }

        /// <summary>Server: a player solved a lock panel of the vault; all three — its door opens.</summary>
        void SolveConsoleServer(PlayerController player, int console)
        {
            var l = ActiveLevel.Layout;
            if (Phase != RunPhase.Playing || l == null || l.Objective != ObjectiveKind.Vault || console < 0 || console >= l.VaultConsoles.Count
                || IsOpened(OpenKeys.Console(console))) return;
            m_Opened.Add(OpenKeys.Console(console));
            OpenedVersion++;
            int solved = VaultSolved;
            if (solved < l.VaultConsoles.Count)
            {
                Banner(Loc.Pack("banner.vault_lock", player.Nick, solved, l.VaultConsoles.Count));
                return;
            }
            m_Opened.Add(OpenKeys.Door(l.VaultDoor));
            OpenedVersion++;
            Banner(Loc.Pack("banner.vault_unlocked"));
        }

        /// <summary>Server: a player turns the wheel of the unlocked vault door — it opens (and stays open).</summary>
        void OpenVaultServer(int door)
        {
            var l = ActiveLevel.Layout;
            if (Phase != RunPhase.Playing || l == null || l.Objective != ObjectiveKind.Vault || door != l.VaultDoor
                || !IsOpened(OpenKeys.Door(door)) || IsOpened(OpenKeys.Stage(JobStage.VaultOpen))) return;
            m_Opened.Add(OpenKeys.Stage(JobStage.VaultOpen));
            RaiseDangerServer(DangerEvent.Objective);
            OpenedVersion++;
        }

        /// <summary>
        /// Server, every frame of a house: the stages that are not a player's action — the vault seen (its door revealed on
        /// the team's map), somebody inside the opened vault, the cage's key in somebody's backpack (dropped again: not).
        /// </summary>
        void UpdateObjective()
        {
            var l = ActiveLevel.Layout;
            if (l == null || l.Objective == ObjectiveKind.None) return;
            if (l.Objective == ObjectiveKind.Vault)
            {
                if (!IsOpened(OpenKeys.Stage(JobStage.VaultFound)) && l.VaultDoorway >= 0 && Exploration != null)
                {
                    var d = l.Doorways[l.VaultDoorway].Position;
                    if (MapSketch.AnyRevealed(Exploration, LevelLayout.FloorOf(d.y), new Rect(d.x - 0.75f, d.z - 0.75f, 1.5f, 1.5f))) SetStage(OpenKeys.Stage(JobStage.VaultFound), true);
                }
                if (!IsOpened(OpenKeys.Stage(JobStage.VaultEntered)) && l.VaultDoor >= 0 && IsOpened(OpenKeys.Stage(JobStage.VaultOpen)))
                    foreach (var p in PlayerController.All)
                        if (!p.Downed && l.Plan.RoomAt(p.transform.position + Vector3.up * 0.3f)?.Id == l.VaultRoom)
                        {
                            SetStage(OpenKeys.Stage(JobStage.VaultEntered), true);
                            Banner(Loc.Pack("banner.vault_entered", p.Nick));
                            break;
                        }
                return;
            }
            bool held = false;
            foreach (var p in PlayerController.All)
                if (Cage.HasKey(p)) { held = true; break; }
            SetStage(OpenKeys.Stage(JobStage.CageKeyHeld), held && !ObjectiveDone);
        }

        void SetStage(int key, bool on)
        {
            if (on == IsOpened(key)) return;
            if (on) m_Opened.Add(key); else m_Opened.Remove(key);
            OpenedVersion++;
        }

        /// <summary>
        /// Server: E at the cage. With its key: free the hostage. Without: the hostage points out the guard who carries it —
        /// marked for the whole team (seen through walls) — or, if it lies about already, where it lies.
        /// </summary>
        void FreeHostageServer(PlayerController player, int prop)
        {
            var l = ActiveLevel.Layout;
            if (Phase != RunPhase.Playing || l == null || l.Objective != ObjectiveKind.Hostage || prop != l.Cage || IsOpened(OpenKeys.CageOpen(prop))) return;
            var inventory = player.GetComponent<PlayerInventory>();
            if (inventory == null) return;
            if (!inventory.TakeHeldServer(ItemCatalog.CageKey))
            {
                if (inventory.Backpack.Has(ItemCatalog.CageKey)) return; // in the backpack: take it in hand first
                SetStage(OpenKeys.Stage(JobStage.CageFound), true);
                PointOutKeyServer(player);
                return;
            }
            SetStage(OpenKeys.Stage(JobStage.CageFound), true);
            m_Opened.Add(OpenKeys.CageOpen(prop));
            OpenedVersion++;
            Camp.PersonRescued();
            var cage = Interactable.All.FirstOrDefault(i => i.Kind == UseKind.Cage && i.Index == prop);
            var at = cage != null ? cage.transform.position + cage.transform.forward * (HouseFeatures.CageSize / 2f + 0.5f) : l.Props[prop].Position;
            byte color = (byte)Mathf.Clamp(Objectives.HostageRewardColor, 0, ItemCatalog.Colors.Length - 1);
            SpawnItemServer(ItemCatalog.Diamond, color, at + Vector3.up * 0.05f, 0f);
            Banner(Loc.Pack("banner.hostage_free", player.Nick));
        }

        /// <summary>Server: the guard with the cage's key marked for everyone (a long mark), or the key's spot pinged if it lies about.</summary>
        void PointOutKeyServer(PlayerController player)
        {
            var carrier = Detector.All.FirstOrDefault(d => d.Cargo >= 0 && Detector.DecodeCargo(d.Cargo).shape == ItemCatalog.CageKey);
            if (carrier != null)
            {
                carrier.MarkServer(Session.ServerTimeF + KeyCarrierMark);
                Link.BroadcastPing(player.ClientId, PingKind.Enemy, carrier.Position, carrier.NetId);
                Banner(Loc.Pack("banner.hostage_points"));
                return;
            }
            var key = WorldItem.All.FirstOrDefault(i => i.Shape == ItemCatalog.CageKey);
            if (key == null) return;
            Link.BroadcastPing(player.ClientId, PingKind.Thing, key.transform.position, 0);
            Banner(Loc.Pack("banner.hostage_points"));
        }
    }
}
