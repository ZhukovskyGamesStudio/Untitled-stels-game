using System.Collections.Generic;
using Stealth.Audio;
using Stealth.Configs;
using Stealth.Game;
using Stealth.Items;
using Stealth.Player;
using Stealth.UI;
using UnityEngine;

namespace Stealth.Vehicles
{
    /// <summary>The car → network: things everyone must hear.</summary>
    public interface ICarLink
    {
        void SendHorn();
    }
}
