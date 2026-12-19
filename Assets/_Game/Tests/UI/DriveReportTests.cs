using System.Linq;
using NUnit.Framework;
using Stealth.Configs;
using Stealth.UI;
using Stealth.Vehicles;
using UnityEditor;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>The last house's report on the drive stands outside the car, before its own windscreen.</summary>
    public class DriveReportTests
    {
        [TestCase("Van")]
        [TestCase("Car")]
        public void TheReportStandsOutsideBeforeTheCarsOwnWindscreen(string name)
        {
            var car = Object.Instantiate(AssetDatabase.LoadAssetAtPath<Car>($"Assets/_Game/Prefabs/Vehicles/{name}.prefab"));
            var report = Object.Instantiate(AssetDatabase.LoadAssetAtPath<DriveReportView>("Assets/_Game/Prefabs/UI/DriveReport.prefab"));
            try
            {
                car.ApplySides(GameConfig.Load().Run.Car);
                foreach (var c in car.GetComponentsInChildren<Collider>(true)) c.enabled = false;
                var model = car.Model.GetComponentsInChildren<MeshFilter>().Where(f => f.sharedMesh != null).Select(f =>
                {
                    var c = f.gameObject.AddComponent<MeshCollider>();
                    c.sharedMesh = f.sharedMesh;
                    return c;
                }).ToArray();
                report.PlaceBefore(car);
                Physics.SyncTransforms();
                var sheet = report.transform;
                var half = new Vector3(0.0015f * 380f, report.Height / 2f, 0.002f);
                var touched = Physics.OverlapBox(sheet.position, half, sheet.rotation).Where(model.Contains).Select(c => c.name).ToArray();
                Assert.IsEmpty(touched, "the sheet goes through the car");
                // behind the sheet's lower half and middle, towards the cab, the windscreen comes first and close (its top may stand over a low roof)
                for (int x = -1; x <= 1; x++)
                for (int y = -1; y <= 0; y++)
                {
                    var from = sheet.TransformPoint(new Vector3(x * 300f, y * 170f, 0f));
                    var hit = Physics.RaycastAll(from, -car.transform.forward, 5f).Where(h => model.Contains(h.collider)).OrderBy(h => h.distance).FirstOrDefault();
                    Assert.IsNotNull(hit.collider, $"({x}, {y}): no car behind the sheet");
                    StringAssert.StartsWith("Glass", hit.collider.name, $"({x}, {y}): the glass is what stands behind the sheet");
                    Assert.Less(hit.distance, 0.35f, $"({x}, {y}): close before the glass");
                }
            }
            finally
            {
                Object.DestroyImmediate(car.gameObject);
                Object.DestroyImmediate(report.gameObject);
            }
        }
    }
}
