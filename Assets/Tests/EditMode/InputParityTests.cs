using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace GrannyChaos.InputCore.Tests
{
    /// <summary>
    /// EditMode tests (Window > General > Test Runner > EditMode > Run All): the same press pattern on the keyboard and
    /// on the touch buttons must give the same steps and throws on the same frames.
    /// </summary>
    public class InputParityTests
    {
        private static IEnumerable<string> PatternNames()
        {
            return InputParityScenarios.Patterns().Keys;
        }

        [TestCaseSource(nameof(PatternNames))]
        public void KeyboardAndTouchGiveIdenticalStepsAndThrows(string name)
        {
            List<InputParityScenarios.Press> pattern = InputParityScenarios.Patterns()[name];
            int frames = InputParityScenarios.FramesFor(pattern);
            InputParityScenarios.Result kb = InputParityScenarios.RunKeyboard(pattern, frames);
            InputParityScenarios.Result touch = InputParityScenarios.RunTouch(pattern, frames);
            Debug.Log("[InputParity] " + name + "\n  keyboard: " + kb + "\n  touch:    " + touch);
            Assert.IsTrue(kb.SameAs(touch), name + "\nkeyboard: " + kb + "\ntouch:    " + touch);
        }

        [Test]
        public void HoldingIsOneStep()
        {
            List<InputParityScenarios.Press> pattern = new List<InputParityScenarios.Press> { InputParityScenarios.P(1, InputParityScenarios.Btn.Up, 5, 300) };
            Assert.AreEqual(1, InputParityScenarios.RunTouch(pattern, 320).Steps(1));
            Assert.AreEqual(1, InputParityScenarios.RunKeyboard(pattern, 320).Steps(1));
        }
    }
}
