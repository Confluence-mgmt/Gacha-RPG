using System.Globalization;
using Game.Purchases;
using NUnit.Framework;

namespace Game.MoneyShop.Tests
{
    /// <summary>A part of a price in the words of the store. Wrong here is wrong about money, so in doubt it says nothing.</summary>
    public sealed class StoreMoneyTests
    {
        [TestCase("5,99 €", "5.99", 5, 13, "2,31 €")] // 2.3038 is never shown as less than it is
        [TestCase("$4.99", "4.99", 5, 13, "$1.92")]
        [TestCase("2,29 €", "2.29", 160, 1, "366,40 €")]
        [TestCase("$19.99", "19.99", 1000, 1, "$19990.00")]
        [TestCase("Rp 1.888.888,00", "1888888", 15, 1, "Rp 28.333.320,00")]
        [TestCase("¥1,200", "1200", 1, 7, "¥172")]
        [TestCase("¥1,200", "1200", 7, 1, "¥8,400")]
        [TestCase("₩900", "900", 2, 1, "₩1800")]
        [TestCase("KD 1.250", "1.25", 1, 3, "KD 0.417")] // three places after the point, and no thousands
        [TestCase("1 234,50 zł", "1234.5", 1, 1, "1 234,50 zł")]
        [TestCase("CHF 1'234.50", "1234.5", 2, 1, "CHF 2'469.00")]
        [TestCase("5 €", "5", 1, 2, "3 €")]
        public void AsTheStoreWritesIt(string text, string amount, long times, long of, string expected) =>
            Assert.AreEqual(expected, StoreMoney.Times(new StorePrice(text, decimal.Parse(amount, CultureInfo.InvariantCulture)), times, of));

        [TestCase("1.250 €", "12.5")] // the words and the number are not the same
        [TestCase("free", "1")]
        [TestCase("", "1")]
        [TestCase("٥٫٩٩", "5.99")]
        [TestCase("5,99 €", "0")] // the store gave no number
        [TestCase("2 for 5,99 €", "5.99")]
        [TestCase("2 for 5,99 €", "25.99")]
        public void InDoubtNothing(string text, string amount) => Assert.IsNull(StoreMoney.Times(new StorePrice(text, decimal.Parse(amount, CultureInfo.InvariantCulture)), 1, 2));

        [Test]
        public void NothingBreaksIt()
        {
            Assert.IsNull(StoreMoney.Times(new StorePrice("79228162514264337593543950335", decimal.MaxValue), long.MaxValue));
            foreach (var (times, of) in new[] { (0L, 1L), (1L, 0L), (-1L, 1L) }) Assert.IsNull(StoreMoney.Times(new StorePrice("5,99 €", 5.99m), times, of));
        }
    }
}
