using NUnit.Framework;
using Stealth.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Stealth.Tests
{
    /// <summary>The loading screens of the menu's and the HUD's prefabs (<see cref="LoadingScreen"/>).</summary>
    public class LoadingScreenTests
    {
        const string Ui = "Assets/_Game/Prefabs/UI";

        [Test]
        public void TheMenuAndTheHudEachHaveAWholeLoadingScreen()
        {
            var menu = AssetDatabase.LoadAssetAtPath<GameObject>($"{Ui}/Menu.prefab").GetComponent<GameMenu>();
            var hud = AssetDatabase.LoadAssetAtPath<GameObject>($"{Ui}/HUD.prefab").GetComponent<GameHUD>();
            foreach (var (view, page) in new[] { (menu.Loading, menu.MainPage.transform), (hud.LoadingScreen, hud.LoadingFade.transform) })
            {
                Assert.IsNotNull(view, "it has one");
                Assert.IsFalse(view.gameObject.activeSelf, "hidden until something loads");
                Assert.IsTrue(view.Group != null && view.Title != null && view.Word != null && view.Bar != null && view.Percent != null && view.Quit != null, "all its parts are wired");
                Assert.IsTrue(view.GetComponent<Image>().raycastTarget, "nothing under it is clicked");
                Assert.AreEqual(1f, view.GetComponent<Image>().color.a, 1e-3f, "nothing under it is seen");
                Assert.AreSame(page.parent, view.transform.parent);
                Assert.Greater(view.transform.GetSiblingIndex(), page.GetSiblingIndex(), "drawn over the page");
            }
        }

        [Test]
        public void ItShowsWhereToAndOffersTheWayOutOnlyWhenTheLoadingFailed()
        {
            var made = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>($"{Ui}/Menu.prefab"));
            try
            {
                var view = made.GetComponent<GameMenu>().Loading;
                view.Show(true, "USG", 0.5f);
                Assert.IsTrue(view.gameObject.activeSelf);
                Assert.AreEqual("USG", view.Title.text);
                Assert.AreEqual(Loc.T("boot.loading"), view.Word.text);
                Assert.IsFalse(view.Quit.gameObject.activeSelf);
                view.Show(true, "USG", 0.5f, failed: true);
                Assert.AreEqual(Loc.T("loading.failed"), view.Word.text);
                Assert.IsTrue(view.Quit.gameObject.activeSelf);
                view.Show(false);
                Assert.IsFalse(view.Group.blocksRaycasts, "what is under it answers again while it goes");
                view.Hide();
                Assert.IsFalse(view.gameObject.activeSelf);
            }
            finally { Object.DestroyImmediate(made); }
        }
    }
}
