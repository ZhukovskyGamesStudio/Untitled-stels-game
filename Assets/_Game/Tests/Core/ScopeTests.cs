using System.Collections.Generic;
using NUnit.Framework;

namespace Stealth.Tests
{
    /// <summary>How long state lives (<see cref="Scopes"/>, <see cref="Scoped{T}"/>): a scope that begins renews itself and every scope inside it.</summary>
    public class ScopeTests
    {
        [Test]
        public void AScopeRenewsItselfAndTheScopesInsideIt()
        {
            int app = Scopes.Generation(Scope.App), session = Scopes.Generation(Scope.Session);
            int run = Scopes.Generation(Scope.Run), house = Scopes.Generation(Scope.House);
            Scopes.Begin(Scope.Run);
            Assert.AreEqual(app, Scopes.Generation(Scope.App));
            Assert.AreEqual(session, Scopes.Generation(Scope.Session));
            Assert.AreNotEqual(run, Scopes.Generation(Scope.Run));
            Assert.AreNotEqual(house, Scopes.Generation(Scope.House), "a new run is a new house too");
        }

        [Test]
        public void AScopedValueIsMadeAfreshInEachInstanceOfItsScope()
        {
            int made = 0;
            var claims = new Scoped<List<int>>(Scope.House, () => { made++; return new List<int>(); });
            claims.Value.Add(7);
            Assert.AreEqual(1, claims.Value.Count, "the same house: the same list");
            Assert.AreEqual(1, made);
            Scopes.Begin(Scope.House);
            Assert.AreEqual(0, claims.Value.Count, "the next house: a fresh one");
            Assert.AreEqual(2, made);
        }

        [Test]
        public void AnInnerScopeLeavesAnOuterValueAlone()
        {
            var team = new Scoped<int>(Scope.Session) { Value = 3 };
            var seen = new Scoped<int>(Scope.House) { Value = 5 };
            Scopes.Begin(Scope.House);
            Assert.AreEqual(3, team.Value);
            Assert.AreEqual(0, seen.Value, "no maker: the default");
            Scopes.Begin(Scope.Session);
            Assert.AreEqual(0, team.Value);
        }
    }
}
