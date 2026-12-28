using System;
using System.Globalization;
using System.Linq;
using Game.Purchases;

namespace Game.MoneyShop
{
    /// <summary>
    /// A part of a price, or several of it, written as the store writes that price: "5,99 €" for 13 crystals makes "2,31 €" for 5. The app knows
    /// no currency and no way to write one. It looks where the number stands in the words of the store, and only when it finds the very number
    /// that the store gave beside them. Else it says nothing.
    /// </summary>
    public static class StoreMoney
    {
        /// <summary>Never less than it is: rounded up to the smallest coin that the price itself shows. Null: these words cannot be read for sure.</summary>
        public static string? Times(StorePrice price, long times, long of = 1)
        {
            if (times <= 0 || of <= 0) return null;
            try { return Write(price, price.Amount * times / of); }
            catch (OverflowException) { return null; }
        }

        /// <summary>This sum as the store writes that price.</summary>
        public static string? Write(StorePrice price, decimal sum)
        {
            if (price.Amount <= 0 || sum <= 0 || Number(price) is not { } at) return null;
            decimal one = 1;
            for (var i = 0; i < at.Decimals; i++) one *= 10;
            decimal coins;
            try { coins = Math.Ceiling(sum * one); }
            catch (OverflowException) { return null; }
            var digits = coins.ToString("0", CultureInfo.InvariantCulture).PadLeft(at.Decimals + 1, '0');
            var whole = digits.Substring(0, digits.Length - at.Decimals);
            if (at.Group is { } group)
                for (var i = whole.Length - 3; i > 0; i -= 3) whole = whole.Insert(i, group.ToString());
            return price.Text.Substring(0, at.Start) + whole + (at.Decimals > 0 ? at.Point + digits.Substring(digits.Length - at.Decimals) : "") + price.Text.Substring(at.End);
        }

        private static (int Start, int End, int Decimals, string Point, char? Group)? Number(StorePrice price)
        {
            var text = price.Text;
            int start = text.ToList().FindIndex(IsDigit), end = text.ToList().FindLastIndex(IsDigit) + 1;
            if (start < 0 || end - start > 24) return null;
            var words = text.Substring(start, end - start);
            var signs = words.Select((c, i) => (c, i)).Where(s => !IsDigit(s.c)).ToArray();
            if (words.Any(char.IsLetter)) return null; // two numbers, and not one
            var digits = decimal.Parse(string.Concat(words.Where(IsDigit)), CultureInfo.InvariantCulture);
            // The last sign stands before the cents, or it parts the thousands as the others do. Only the number of the store tells which.
            if (signs.Length > 0)
            {
                var decimals = words.Length - 1 - signs[signs.Length - 1].i;
                var parted = digits;
                for (var i = 0; i < decimals; i++) parted /= 10;
                if (parted == price.Amount) return (start, end, decimals, signs[signs.Length - 1].c.ToString(), signs.Length > 1 ? signs[0].c : (char?)null);
            }
            return digits == price.Amount ? (start, end, 0, "", signs.Length > 0 ? signs[0].c : (char?)null) : ((int, int, int, string, char?)?)null;
        }

        private static bool IsDigit(char c) => c >= '0' && c <= '9';
    }
}
