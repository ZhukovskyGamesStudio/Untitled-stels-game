using Stealth.Game;
using UnityEngine;

namespace Stealth.Configs
{
    /// <summary>The camp of survivors (metaprogression, Docs/Metaprogression.md): the buildings' thresholds and what their levels open. Edit Data/Config/Meta.asset.</summary>
    [CreateAssetMenu(menuName = "Stealth/Config/Meta", fileName = "Meta")]
    public class MetaConfig : ScriptableObject
    {
        public MetaSettings Rules = new();
    }
}
