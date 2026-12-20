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
    /// <summary>The car → network: where another peer drives it, things everyone must hear.</summary>
    public interface ICarLink
    {
        /// <summary>Another peer moves the car: puts it where that peer has it now. Asked by the car, first thing in its frame.</summary>
        void PlaceCar();

        void SendHorn();
    }
}
