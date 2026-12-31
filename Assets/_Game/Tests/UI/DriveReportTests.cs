using System.Linq;
using NUnit.Framework;
using Stealth.Configs;
using Stealth.UI;
using Stealth.Vehicles;
using UnityEditor;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>The last house's report on the drive: on the van's own screens, before the pickup's windscreen from outside.</summary>
    public class DriveReportTests
    {
        [TestCase("Car")]
        public void TheReportStandsOutsideBeforeTheWindscreenOfACarWithoutScreens(string name)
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

        /// <summary>The van's two screens: the report fills each, inside its picture, its letters big enough to be read from the seats that look at it.</summary>
        [TestCase(true)]
        [TestCase(false)]
        public void TheReportFillsEachOfTheVansScreens(bool leftHand)
        {
            var car = Object.Instantiate(AssetDatabase.LoadAssetAtPath<Car>("Assets/_Game/Prefabs/Vehicles/Van.prefab"));
            var report = Object.Instantiate(AssetDatabase.LoadAssetAtPath<DriveReportView>("Assets/_Game/Prefabs/UI/DriveScreen.prefab"));
            try
            {
                car.ApplySides(new CarSettings { LeftHandDrive = leftHand });
                Assert.AreEqual(2, car.OwnScreens.Count);
                Assert.AreEqual(Stealth.Game.LobbyState.MaxPlayers, report.Rows.Length, "a row for everyone");
                for (int i = 0; i < 2; i++)
                {
                    var screen = car.OwnScreens[i];
                    report.PlaceOn(screen);
                    var size = Vector2.Scale(((RectTransform)report.transform).rect.size, report.transform.lossyScale);
                    Assert.IsTrue(size.x <= screen.Picture.x + 1e-3f && size.y <= screen.Picture.y + 1e-3f, $"{screen.name}: inside its picture ({size})");
                    Assert.IsTrue(size.x > screen.Picture.x * 0.9f && size.y > screen.Picture.y * 0.9f, $"{screen.name}: over nearly all of it ({size})");
                    // (a letter's height as the farthest one looking at it sees it, against the steel HUD's smallest on a 1280 × 720 screen)
                    float eyes = car.Seats.Where((_, seat) => seat < 2 == (i == 1)).Max(s => Vector3.Distance(s.position + Vector3.up * 0.75f, screen.transform.position));
                    float letters = report.Rows[0].Title.fontSize * report.transform.lossyScale.y / eyes * Mathf.Rad2Deg;
                    Assert.Greater(letters, 0.6f, $"{screen.name}: a title's letters {letters:0.00}° high from {eyes:0.0} m");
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
