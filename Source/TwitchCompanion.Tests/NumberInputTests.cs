// SPDX-License-Identifier: AGPL-3.0-or-later
using TwitchCompanion.RimWorld.Core;
using Xunit;

namespace TwitchCompanion.RimWorld.Tests
{
    public class NumberInputTests
    {
        [Theory]
        [InlineData("55", 55f)]
        [InlineData(" 15 ", 15f)]
        [InlineData("600", 600f)]
        public void Nimmt_ganze_Zahlen_im_Bereich(string text, float expected)
        {
            Assert.True(NumberInput.TryRead(text, 15f, 600f, true, out float value));
            Assert.Equal(expected, value);
        }

        [Theory]
        [InlineData("5")]
        [InlineData("601")]
        [InlineData("")]
        [InlineData(null)]
        [InlineData("abc")]
        [InlineData("-20")]
        [InlineData("20,5")]
        public void Laesst_den_alten_Wert_stehen(string text) => Assert.False(NumberInput.TryRead(text, 15f, 600f, true, out _));

        [Theory]
        [InlineData("2,5")]
        [InlineData("2.5")]
        public void Kommazahl_mit_Komma_oder_Punkt(string text)
        {
            Assert.True(NumberInput.TryRead(text, 0.1f, 48f, false, out float value));
            Assert.Equal(2.5f, value);
        }
    }
}
