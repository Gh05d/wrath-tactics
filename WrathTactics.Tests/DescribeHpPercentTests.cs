using WrathTactics.Engine;
using Xunit;

namespace WrathTactics.Tests {
    public class DescribeHpPercentTests {
        [Theory]
        [InlineData(62, 125, "49.6")]
        [InlineData(50, 100, "50")]
        [InlineData(0, 100, "downed")]
        [InlineData(-5, 100, "downed")]
        public void Shows_the_compared_value(int hpLeft, int maxHp, string expected) {
            Assert.Equal(expected, ConditionEvaluator.DescribeHpPercent(hpLeft, maxHp));
        }
    }
}
