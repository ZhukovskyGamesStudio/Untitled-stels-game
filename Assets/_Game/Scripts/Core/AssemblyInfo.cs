using System.Runtime.CompilerServices;

// What a component keeps for its prefab (the references and numbers the asset builder wires: `[SerializeField] internal`)
// is this assembly's own; the builder, the tests and the autopilot set and read it too.
[assembly: InternalsVisibleTo("Stealth.Editor")]
[assembly: InternalsVisibleTo("Stealth.Dev")]
[assembly: InternalsVisibleTo("Stealth.Tests.Core")]
[assembly: InternalsVisibleTo("Stealth.Tests.Game")]
[assembly: InternalsVisibleTo("Stealth.Tests.UI")]
[assembly: InternalsVisibleTo("Stealth.Tests.Net")]
[assembly: InternalsVisibleTo("Stealth.Tests.Project")]
