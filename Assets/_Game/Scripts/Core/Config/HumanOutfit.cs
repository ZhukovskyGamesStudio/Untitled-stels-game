using System;
using System.Collections.Generic;
using Unity.Loading;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Stealth.Configs
{
    /// <summary>What a rigged human wears: item names of the wardrobe (HumanWardrobe), a slot each.</summary>
    [System.Serializable]
    public class HumanOutfit
    {
        [Tooltip("hoodie / shirt / vest / jumper, jeans / slacks / cargo / wide, sneakers / flats / boots / red_sneakers, messy / bob / buzz / bun, beard, headphones / torch / beret, glasses")]
        public string[] Items = new string[0];
    }
}
