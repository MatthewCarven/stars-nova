using Nova.Common;
using NUnit.Framework;

namespace Nova.Tests.UnitTests
{
    [TestFixture]
    public class GravityTest
    {
        /// <summary>
        /// EnvironmentValueToBarPosition must be the exact inverse of
        /// BarPositionToEnvironmentValue, so converting a click to gravity and back
        /// recovers the original click. Regression test for the gravity-range FIXME
        /// (the old linear value*10 conversion did not round-trip).
        /// </summary>
        [Test]
        public void GravityPositionRoundTrip()
        {
            for (int pos = 0; pos <= 100; pos++)
            {
                double value = Gravity.BarPositionToEnvironmentValue(pos);
                int back = Gravity.EnvironmentValueToBarPosition(value);
                Assert.AreEqual(pos, back, "round-trip failed at position " + pos);
            }
        }

        [Test]
        public void GravityIdealMapsToPosition50()
        {
            Assert.AreEqual(50, Gravity.EnvironmentValueToBarPosition(1.0));
            Assert.AreEqual(1.0, Gravity.BarPositionToEnvironmentValue(50));
        }
    }
}
