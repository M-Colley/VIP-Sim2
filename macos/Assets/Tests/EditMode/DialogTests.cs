using System;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace VipSim.Tests
{
    /// <summary>
    /// A click in a dialog must not reach the interface behind it: a tab of the F1 panel lies over
    /// the window list, and the click began to capture whichever window was listed there.
    /// </summary>
    public class DialogTests
    {
        private GameObject _go;
        private Component _window;

        private void Call(string method) => _window.GetType().GetMethod(method).Invoke(_window, null);

        private static Canvas Blocker() =>
            Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude)
                .SingleOrDefault(c => c.sortingOrder == short.MaxValue);

        [SetUp]
        public void Make()
        {
            _go = new GameObject("window");
            _go.SetActive(false);
            _window = _go.AddComponent(Type.GetType("TransparentWindow, Assembly-CSharp", true));
        }

        [TearDown]
        public void Clean()
        {
            Object.DestroyImmediate(_go);
            foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include))
                if (c.sortingOrder == short.MaxValue) Object.DestroyImmediate(c.gameObject);
        }

        [TestCase("Info")]
        [TestCase("Tutorial")]
        [TestCase("Calibration")]
        public void AnOpenDialogTakesEveryClick(string dialog)
        {
            Assert.IsNull(Blocker(), "before");
            Call($"enable{dialog}State");
            var blocker = Blocker();
            Assert.IsNotNull(blocker, "while open");
            Assert.AreEqual(RenderMode.ScreenSpaceOverlay, blocker.renderMode);
            Assert.IsNotNull(blocker.GetComponent<GraphicRaycaster>());
            Assert.IsTrue(blocker.GetComponent<Graphic>().raycastTarget);
            Assert.AreEqual(0f, blocker.GetComponent<Graphic>().color.a, "it must not be visible");
            Call($"disable{dialog}State");
            Assert.IsNull(Blocker(), "after");
        }

        [Test]
        public void TheInterfaceStaysCoveredUntilTheLastDialogCloses()
        {
            Call("enableInfoState");
            Call("enableTutorialState");
            Call("disableInfoState");
            Assert.IsNotNull(Blocker());
            Call("disableTutorialState");
            Assert.IsNull(Blocker());
        }
    }
}
