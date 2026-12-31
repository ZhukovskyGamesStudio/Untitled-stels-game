using Stealth.Configs;
using Stealth.Enemies;
using Stealth.Game;
using Stealth.Items;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Player
{
    /// <summary>
    /// The F4 panel's cheats on a player: the owner asks (only a build with cheats), the server carries them out (only a server build with cheats).
    /// </summary>
    public sealed class PlayerCheats
    {
        // what it takes from the run (null with no game)
        static GameCamp CampSite => Run.CampSite;
        static GameCheats Cheats => Run.Cheats;
        static IRunCommands Commands => Run.Commands;
        static GameShowroom Showroom => Run.Showroom;
        static GameZoo Zoo => Run.Zoo;
        static GameWard Ward => Run.Ward;

        readonly PlayerController m_Player;

        internal PlayerCheats(PlayerController owner)
        {
            m_Player = owner;
        }

        public void RequestCheat(Cheat cheat, bool on) => RequestCheat(cheat, on ? 1 : 0);

        /// <summary>Owner: a cheat from the F4 panel with its argument (<see cref="CheatArgs"/>).</summary>
        public void RequestCheat(Cheat cheat, int arg)
        {
            if (!BuildVariants.HasCheats) return; // (a release player has no cheats)
            // the owner runs its own gas and footsteps: it keeps the flags too (the server's copy is what robots use)
            if (cheat == Cheat.Invulnerable) m_Player.Invulnerable = arg != 0;
            if (cheat == Cheat.Invisible) m_Player.Invisible = arg != 0;
            m_Player.Link.SendCheat(cheat, arg);
        }

        public void CheatServer(Cheat cheat, bool on) => CheatServer(cheat, on ? 1 : 0);

        public void CheatServer(Cheat cheat, int arg)
        {
            bool on = arg != 0;
            switch (cheat)
            {
                case Cheat.Invulnerable:
                    m_Player.Invulnerable = on;
                    if (on) m_Player.Vitals.RestoreServer();
                    break;
                case Cheat.Invisible: m_Player.Invisible = on; break;
                case Cheat.KillRobots: Commands?.KillAllRobotsServer(); break;
                case Cheat.FillQuota: Commands?.FillQuotaServer(); break;
                case Cheat.SpawnItem:
                {
                    var (shape, color) = CheatArgs.ItemOf(arg);
                    Cheats?.CheatItemServer(m_Player, shape, color);
                    break;
                }
                case Cheat.SetUpgrade:
                {
                    var (upgrade, level) = CheatArgs.UpgradeOf(arg);
                    Cheats?.CheatUpgradeServer(upgrade, level);
                    break;
                }
                case Cheat.SetCamp:
                {
                    var (building, level) = CheatArgs.CampOf(arg);
                    CampSite?.CheatCampServer(building, level);
                    break;
                }
                case Cheat.ResetCamp: CampSite?.ResetCampServer(); break;
                case Cheat.Showroom: Showroom?.ShowroomServer(); break;
                case Cheat.Zoo: Zoo?.ZooServer(); break;
                case Cheat.Ward: Ward?.WardServer(); break;
                default:
                    if (cheat >= Cheat.StartHouse) Commands?.SwitchHouseServer((Stealth.Level.HouseKind)(cheat - Cheat.StartHouse));
                    break;
            }
        }

        /// <summary>Server: a player asks for a cheat — carried out only if m_Player (the server's) player is a development build.</summary>
        public void OnCheatRequest(Cheat cheat, int arg)
        {
            if (BuildVariants.HasCheats) CheatServer(cheat, arg);
        }
    }
}
