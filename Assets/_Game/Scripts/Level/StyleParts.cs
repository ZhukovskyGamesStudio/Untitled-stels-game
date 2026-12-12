using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// A thing with a model of its own in one visual style (the vending machine in the quiet facility): in that style its
    /// <see cref="Own"/> parts show and the <see cref="Default"/> ones hide, in every other style the other way round.
    /// Looks only — colliders and gameplay stay on the object itself. <see cref="VisualStyles"/> switches them all with the style.
    /// </summary>
    public class StyleParts : MonoBehaviour
    {
        [Tooltip("The style (asset name, e.g. S16_Derelict) that has its own model")]
        [SerializeField] internal string Style;
        [Tooltip("In a house furnished with models of its own (the abandoned facility) the Default parts show: its furniture takes their place")]
        [SerializeField] internal bool NotWhereFurnished;
        [SerializeField] internal GameObject[] Own = new GameObject[0];
        [SerializeField] internal GameObject[] Default = new GameObject[0];

        static readonly List<StyleParts> s_All = new();
        public static readonly Registry<StyleParts> All = new(s_All);

        void OnEnable()
        {
            s_All.Add(this);
            Show(VisualStyles.Current != null ? VisualStyles.Current.name : null);
        }

        void OnDisable() => s_All.Remove(this);

        /// <summary>Shows the parts for the style named <paramref name="style"/> (null = the base look).</summary>
        public void Show(string style)
        {
            bool own = style != null && style == Style && !(NotWhereFurnished && VisualStyles.HouseFamily != Stealth.Configs.ModelFamily.None);
            foreach (var go in Own)
                if (go != null && go.activeSelf != own) go.SetActive(own);
            foreach (var go in Default)
                if (go != null && go.activeSelf == own) go.SetActive(!own);
        }

        /// <summary>Every such thing in the scene to the current style.</summary>
        public static void ShowAll(string style)
        {
            foreach (var p in All) p.Show(style);
        }

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_All.Clear();
        }
    }
}
