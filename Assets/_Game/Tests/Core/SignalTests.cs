using NUnit.Framework;

namespace Stealth.Tests
{
    /// <summary>Static signals whose listeners never outlive what they belong to (<see cref="Signal{T}"/>).</summary>
    public class SignalTests
    {
        [Test]
        public void AListenerHearsUntilItLetsGo()
        {
            var s = new Signal<int>();
            int heard = 0;
            void Hear(int n) => heard += n;
            s.Listen(Hear);
            s.Raise(2);
            s.Unlisten(Hear);
            s.Raise(5);
            Assert.AreEqual(2, heard);
        }

        [Test]
        public void AScopedListenerIsGoneWhenItsScopeBeginsAnew()
        {
            var s = new Signal();
            int house = 0, session = 0;
            s.Listen(() => house++, Scope.House);
            s.Listen(() => session++, Scope.Session);
            s.Raise();
            Scopes.Begin(Scope.House);
            s.Raise();
            Assert.AreEqual(1, house, "the next house: not heard");
            Assert.AreEqual(2, session);
            Assert.AreEqual(1, s.Count);
        }

        [Test]
        public void ANewPlayDropsEveryListener()
        {
            var s = new Signal<int, int>();
            s.Listen((a, b) => { });
            Scopes.Begin(Scope.App);
            Assert.AreEqual(0, s.Count, "a Play restarts the process as far as listeners go");
        }

        [Test]
        public void AListenerMayLetGoWhileItIsCalled()
        {
            var s = new Signal();
            int calls = 0;
            void Once() { calls++; s.Unlisten(Once); }
            s.Listen(Once);
            s.Listen(() => calls += 10, Scope.App);
            s.Raise();
            s.Raise();
            Assert.AreEqual(21, calls);
        }
    }
}
