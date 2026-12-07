using System;
using System.Globalization;

// based on BreakInfinity.cs by Razenpok (https://github.com/Razenpok/BreakInfinity.cs),
// itself a port of break_infinity.js by Patashu
//
// reworked for fission clicker:
//   - the exponent is a double instead of a long, so numbers reach about 1e(1.79e308) instead of about 1e(9e15)
//     (past 1e(9e15) the exponent can no longer count by ones, so the mantissa stops mattering there)
//   - nothing throws or wraps around: a result too big to hold becomes infinity, one too small becomes 0
//   - 0 times anything is 0, even infinity, so an unused currency never turns into nan

namespace BreakInfinity
{
    // value = mantissa * 10 ^ exponent
    // the mantissa is in [1, 10) (negative numbers use a negative mantissa) and the exponent is always whole
    // zero, infinity and nan keep an exponent of 0
    public readonly struct BigDouble : IFormattable, IComparable, IComparable<BigDouble>, IEquatable<BigDouble>
    {
        // two numbers more than this many powers of ten apart add up to just the bigger one
        private const int MaxSignificantDigits = 17;

        // the powers of ten a plain double can hold
        private const int DoubleExpMax = 308;
        private const int DoubleExpMin = -324;

        public double Mantissa { get; }
        public double Exponent { get; }

        private BigDouble(double mantissa, double exponent)
        {
            Mantissa = mantissa;
            Exponent = exponent;
        }

        public BigDouble(double value)
        {
            this = FromDouble(value);
        }

        public static readonly BigDouble Zero = new BigDouble(0.0, 0.0);
        public static readonly BigDouble One = new BigDouble(1.0, 0.0);
        public static readonly BigDouble NaN = new BigDouble(double.NaN, 0.0);
        public static readonly BigDouble PositiveInfinity = new BigDouble(double.PositiveInfinity, 0.0);
        public static readonly BigDouble NegativeInfinity = new BigDouble(double.NegativeInfinity, 0.0);

        // ---------- building ----------

        public static BigDouble FromDouble(double value)
        {
            if (double.IsNaN(value))
            {
                return NaN;
            }

            if (double.IsInfinity(value))
            {
                return Overflow(value);
            }

            return value == 0 ? Zero : Normalize(value, 0);
        }

        // brings any mantissa and exponent back to a mantissa in [1, 10) and a whole exponent
        public static BigDouble Normalize(double mantissa, double exponent)
        {
            if (double.IsNaN(mantissa) || double.IsNaN(exponent))
            {
                return NaN;
            }

            if (mantissa == 0 || double.IsNegativeInfinity(exponent))
            {
                return Zero;
            }

            if (double.IsInfinity(mantissa) || double.IsPositiveInfinity(exponent))
            {
                return Overflow(mantissa);
            }

            // a fractional exponent is folded into the mantissa so the exponent stays whole
            var wholeExponent = Math.Floor(exponent);
            if (wholeExponent != exponent)
            {
                mantissa *= Math.Pow(10, exponent - wholeExponent);
                exponent = wholeExponent;
            }

            var size = Math.Abs(mantissa);
            if (size < 1 || size >= 10)
            {
                var shift = Math.Floor(Math.Log10(size));
                mantissa = ScaleByPowerOf10(mantissa, -shift);
                exponent += shift;

                // log10 can land one step off
                if (Math.Abs(mantissa) >= 10)
                {
                    mantissa /= 10;
                    exponent += 1;
                }
                else if (Math.Abs(mantissa) < 1)
                {
                    mantissa *= 10;
                    exponent -= 1;
                }
            }

            if (double.IsPositiveInfinity(exponent))
            {
                return Overflow(mantissa);
            }

            if (double.IsNegativeInfinity(exponent))
            {
                return Zero;
            }

            return new BigDouble(mantissa, exponent);
        }

        public static BigDouble Parse(string value)
        {
            var text = value.Trim();

            // "1.5e300" or "1.5e1E+20" (the exponent itself can be written in e notation)
            var splitIndex = text.IndexOfAny(new[] { 'e', 'E' });
            if (splitIndex > 0 && !text.StartsWith("inf", StringComparison.OrdinalIgnoreCase))
            {
                var mantissa = double.Parse(text.Substring(0, splitIndex), CultureInfo.InvariantCulture);
                var exponent = double.Parse(text.Substring(splitIndex + 1), CultureInfo.InvariantCulture);
                return Normalize(mantissa, exponent);
            }

            return FromDouble(double.Parse(text, CultureInfo.InvariantCulture));
        }

        // ---------- checks ----------

        public static bool IsNaN(BigDouble value)
        {
            return double.IsNaN(value.Mantissa);
        }

        public static bool IsInfinity(BigDouble value)
        {
            return double.IsInfinity(value.Mantissa);
        }

        public static bool IsPositiveInfinity(BigDouble value)
        {
            return double.IsPositiveInfinity(value.Mantissa);
        }

        public static bool IsNegativeInfinity(BigDouble value)
        {
            return double.IsNegativeInfinity(value.Mantissa);
        }

        public static bool IsFinite(BigDouble value)
        {
            return double.IsFinite(value.Mantissa);
        }

        public static int Sign(BigDouble value)
        {
            return IsNaN(value) ? 0 : Math.Sign(value.Mantissa);
        }

        // ---------- converting ----------

        public double ToDouble()
        {
            if (!double.IsFinite(Mantissa) || Mantissa == 0)
            {
                return Mantissa;
            }

            if (Exponent > DoubleExpMax)
            {
                return Mantissa > 0 ? double.PositiveInfinity : double.NegativeInfinity;
            }

            if (Exponent < DoubleExpMin)
            {
                return 0.0;
            }

            var result = ScaleByPowerOf10(Mantissa, Exponent);

            // snap results that are a hair off a whole number (float noise) back onto it
            if (Exponent >= 0 && double.IsFinite(result))
            {
                var rounded = Math.Round(result);
                if (Math.Abs(rounded - result) < 1e-10)
                {
                    return rounded;
                }
            }

            return result;
        }

        public override string ToString()
        {
            return ToString(null, CultureInfo.InvariantCulture);
        }

        public string ToString(string? format)
        {
            return ToString(format, CultureInfo.InvariantCulture);
        }

        // plain number when it fits nicely, otherwise mantissa "e" exponent, and parse can read both back
        public string ToString(string? format, IFormatProvider? formatProvider)
        {
            formatProvider ??= CultureInfo.InvariantCulture;

            if (IsNaN(this))
            {
                return "NaN";
            }

            if (IsInfinity(this))
            {
                return Mantissa > 0 ? "Infinity" : "-Infinity";
            }

            if (Mantissa == 0)
            {
                return "0";
            }

            if (Exponent < 21 && Exponent > -7)
            {
                return ToDouble().ToString(format ?? "R", formatProvider);
            }

            return Mantissa.ToString(format ?? "R", formatProvider) + "e" + Exponent.ToString("R", formatProvider);
        }

        public static implicit operator BigDouble(double value)
        {
            return FromDouble(value);
        }

        public static implicit operator BigDouble(int value)
        {
            return FromDouble(value);
        }

        public static implicit operator BigDouble(long value)
        {
            return FromDouble(value);
        }

        public static implicit operator BigDouble(float value)
        {
            return FromDouble(value);
        }

        // ---------- arithmetic ----------

        public static BigDouble Add(BigDouble left, BigDouble right)
        {
            if (IsNaN(left) || IsNaN(right))
            {
                return NaN;
            }

            // infinity + anything finite is infinity, infinity + -infinity is nan just like double
            if (IsInfinity(left) || IsInfinity(right))
            {
                return FromDouble(left.Mantissa + right.Mantissa);
            }

            if (left.Mantissa == 0)
            {
                return right;
            }

            if (right.Mantissa == 0)
            {
                return left;
            }

            var bigger = left.Exponent >= right.Exponent ? left : right;
            var smaller = left.Exponent >= right.Exponent ? right : left;
            var gap = bigger.Exponent - smaller.Exponent;

            if (gap > MaxSignificantDigits)
            {
                return bigger;
            }

            // scaled up by 1e14 and rounded so sums of whole numbers stay whole (299 + 18 = 317, not 316.99999)
            var mantissa = Math.Round(1e14 * bigger.Mantissa + 1e14 * smaller.Mantissa * PowersOf10.Lookup(-(int)gap));
            return Normalize(mantissa, bigger.Exponent - 14);
        }

        public static BigDouble Subtract(BigDouble left, BigDouble right)
        {
            return Add(left, Negate(right));
        }

        public static BigDouble Multiply(BigDouble left, BigDouble right)
        {
            if (IsNaN(left) || IsNaN(right))
            {
                return NaN;
            }

            // 0 times anything is 0, even infinity
            if (left.Mantissa == 0 || right.Mantissa == 0)
            {
                return Zero;
            }

            if (IsInfinity(left) || IsInfinity(right))
            {
                return Overflow(Math.Sign(left.Mantissa) * Math.Sign(right.Mantissa));
            }

            // 2e3 * 4e5 = (2 * 4)e(3 + 5), an exponent too big for a double becomes infinity in normalize
            return Normalize(left.Mantissa * right.Mantissa, left.Exponent + right.Exponent);
        }

        public static BigDouble Divide(BigDouble left, BigDouble right)
        {
            if (IsNaN(left) || IsNaN(right))
            {
                return NaN;
            }

            if (right.Mantissa == 0)
            {
                return left.Mantissa == 0 ? NaN : Overflow(left.Mantissa);
            }

            if (left.Mantissa == 0)
            {
                return Zero;
            }

            if (IsInfinity(right))
            {
                return IsInfinity(left) ? NaN : Zero;
            }

            if (IsInfinity(left))
            {
                return Overflow(Math.Sign(left.Mantissa) * Math.Sign(right.Mantissa));
            }

            return Normalize(left.Mantissa / right.Mantissa, left.Exponent - right.Exponent);
        }

        public static BigDouble Negate(BigDouble value)
        {
            return new BigDouble(-value.Mantissa, value.Exponent);
        }

        public static BigDouble Abs(BigDouble value)
        {
            return new BigDouble(Math.Abs(value.Mantissa), value.Exponent);
        }

        public static BigDouble operator -(BigDouble value) => Negate(value);
        public static BigDouble operator +(BigDouble left, BigDouble right) => Add(left, right);
        public static BigDouble operator -(BigDouble left, BigDouble right) => Subtract(left, right);
        public static BigDouble operator *(BigDouble left, BigDouble right) => Multiply(left, right);
        public static BigDouble operator /(BigDouble left, BigDouble right) => Divide(left, right);

        // ---------- powers and logs ----------

        public static double Log10(BigDouble value)
        {
            return value.Exponent + Math.Log10(value.Mantissa);
        }

        public static double AbsLog10(BigDouble value)
        {
            return value.Exponent + Math.Log10(Math.Abs(value.Mantissa));
        }

        public static double Ln(BigDouble value)
        {
            return 2.30258509299404568402 * Log10(value);
        }

        public static BigDouble Pow10(double power)
        {
            if (double.IsNaN(power))
            {
                return NaN;
            }

            if (double.IsPositiveInfinity(power))
            {
                return PositiveInfinity;
            }

            if (double.IsNegativeInfinity(power))
            {
                return Zero;
            }

            var wholePower = Math.Floor(power);
            return Normalize(Math.Pow(10, power - wholePower), wholePower);
        }

        public static BigDouble Pow(BigDouble value, BigDouble power)
        {
            return Pow(value, power.ToDouble());
        }

        public static BigDouble Pow(BigDouble value, double power)
        {
            if (IsNaN(value) || double.IsNaN(power))
            {
                return NaN;
            }

            if (power == 0 || value == One)
            {
                return One;
            }

            if (power == 1)
            {
                return value;
            }

            if (value.Mantissa == 0)
            {
                return power > 0 ? Zero : PositiveInfinity;
            }

            if (value.Mantissa < 0)
            {
                // a root of a negative number has no real answer
                if (power % 1 != 0)
                {
                    return NaN;
                }

                var magnitude = Pow(Negate(value), power);
                return Math.Abs(power % 2) == 1 ? Negate(magnitude) : magnitude;
            }

            if (IsInfinity(value))
            {
                return power > 0 ? PositiveInfinity : Zero;
            }

            // exact path: the new exponent is whole and the mantissa's power fits in a double
            var newExponent = value.Exponent * power;
            if (newExponent % 1 == 0 && double.IsFinite(newExponent))
            {
                var newMantissa = Math.Pow(value.Mantissa, power);
                if (double.IsFinite(newMantissa) && newMantissa != 0)
                {
                    return Normalize(newMantissa, newExponent);
                }
            }

            // otherwise work in log space, anything too big comes out as infinity
            return Pow10(power * Log10(value));
        }

        public static BigDouble Sqrt(BigDouble value)
        {
            if (IsNaN(value) || value.Mantissa < 0)
            {
                return NaN;
            }

            if (value.Mantissa == 0 || IsInfinity(value))
            {
                return value;
            }

            // an odd exponent lends one power of ten to the mantissa so it halves evenly
            if (value.Exponent % 2 != 0)
            {
                return Normalize(Math.Sqrt(value.Mantissa * 10), (value.Exponent - 1) / 2);
            }

            return Normalize(Math.Sqrt(value.Mantissa), value.Exponent / 2);
        }

        // ---------- rounding ----------

        public static BigDouble Floor(BigDouble value)
        {
            return RoundWith(value, Math.Floor);
        }

        public static BigDouble Ceiling(BigDouble value)
        {
            return RoundWith(value, Math.Ceiling);
        }

        public static BigDouble Round(BigDouble value)
        {
            return RoundWith(value, Math.Round);
        }

        public static BigDouble Truncate(BigDouble value)
        {
            return RoundWith(value, Math.Truncate);
        }

        // past 17 digits every double is already whole, below that a plain double does the rounding
        private static BigDouble RoundWith(BigDouble value, Func<double, double> rounder)
        {
            if (!IsFinite(value) || value.Mantissa == 0 || value.Exponent >= MaxSignificantDigits)
            {
                return value;
            }

            return FromDouble(rounder(value.ToDouble()));
        }

        public static BigDouble Max(BigDouble left, BigDouble right)
        {
            if (IsNaN(left) || IsNaN(right))
            {
                return NaN;
            }

            return left > right ? left : right;
        }

        public static BigDouble Min(BigDouble left, BigDouble right)
        {
            if (IsNaN(left) || IsNaN(right))
            {
                return NaN;
            }

            return left > right ? right : left;
        }

        // ---------- comparing ----------

        // nan sorts below everything so sorting never throws, the operators return false for nan instead
        private static int Compare(BigDouble left, BigDouble right)
        {
            if (IsNaN(left))
            {
                return IsNaN(right) ? 0 : -1;
            }

            if (IsNaN(right))
            {
                return 1;
            }

            var leftSign = Math.Sign(left.Mantissa);
            var rightSign = Math.Sign(right.Mantissa);

            if (leftSign != rightSign)
            {
                return leftSign.CompareTo(rightSign);
            }

            if (leftSign == 0)
            {
                return 0;
            }

            if (IsInfinity(left) || IsInfinity(right))
            {
                if (IsInfinity(left) && IsInfinity(right))
                {
                    return 0;
                }

                return IsInfinity(left) ? leftSign : -leftSign;
            }

            // same sign: a bigger exponent means a bigger size, which is smaller for negatives
            var exponentOrder = left.Exponent.CompareTo(right.Exponent);
            if (exponentOrder != 0)
            {
                return leftSign > 0 ? exponentOrder : -exponentOrder;
            }

            return left.Mantissa.CompareTo(right.Mantissa);
        }

        public int CompareTo(BigDouble other)
        {
            return Compare(this, other);
        }

        public int CompareTo(object? other)
        {
            if (other == null)
            {
                return 1;
            }

            if (other is BigDouble otherNumber)
            {
                return Compare(this, otherNumber);
            }

            throw new ArgumentException("The parameter must be a BigDouble.");
        }

        public bool Equals(BigDouble other)
        {
            // normalized values are unique, so equal numbers have equal parts (nan never equals anything)
            return Mantissa == other.Mantissa && Exponent == other.Exponent;
        }

        public override bool Equals(object? other)
        {
            return other is BigDouble otherNumber && Equals(otherNumber);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(Mantissa, Exponent);
        }

        public static bool operator ==(BigDouble left, BigDouble right) => left.Equals(right);
        public static bool operator !=(BigDouble left, BigDouble right) => !left.Equals(right);

        public static bool operator <(BigDouble left, BigDouble right)
        {
            return !IsNaN(left) && !IsNaN(right) && Compare(left, right) < 0;
        }

        public static bool operator >(BigDouble left, BigDouble right)
        {
            return !IsNaN(left) && !IsNaN(right) && Compare(left, right) > 0;
        }

        public static bool operator <=(BigDouble left, BigDouble right)
        {
            return !IsNaN(left) && !IsNaN(right) && Compare(left, right) <= 0;
        }

        public static bool operator >=(BigDouble left, BigDouble right)
        {
            return !IsNaN(left) && !IsNaN(right) && Compare(left, right) >= 0;
        }

        // ---------- helpers ----------

        private static BigDouble Overflow(double sign)
        {
            return sign > 0 ? PositiveInfinity : NegativeInfinity;
        }

        // value * 10 ^ power for a whole power, split in two when one step would leave double range
        private static double ScaleByPowerOf10(double value, double power)
        {
            if (power >= DoubleExpMin + 1 && power <= DoubleExpMax)
            {
                return value * PowersOf10.Lookup((int)power);
            }

            var firstHalf = Math.Floor(power / 2);
            return ScaleByPowerOf10(ScaleByPowerOf10(value, firstHalf), power - firstHalf);
        }

        // math.pow(10, n) is slightly off for large n, a table parsed from text is exact
        private static class PowersOf10
        {
            private const int IndexOfZero = -(DoubleExpMin + 1);
            private static readonly double[] Powers = BuildTable();

            private static double[] BuildTable()
            {
                var powers = new double[DoubleExpMax - DoubleExpMin];
                for (var index = 0; index < powers.Length; index++)
                {
                    powers[index] = double.Parse("1e" + (index - IndexOfZero), CultureInfo.InvariantCulture);
                }
                return powers;
            }

            // gives 0 or infinity outside the table instead of throwing
            public static double Lookup(int power)
            {
                var index = IndexOfZero + power;
                if (index < 0)
                {
                    return 0.0;
                }

                if (index >= Powers.Length)
                {
                    return double.PositiveInfinity;
                }

                return Powers[index];
            }
        }
    }
}
