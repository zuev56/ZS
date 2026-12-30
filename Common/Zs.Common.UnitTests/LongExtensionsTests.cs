using System;
using FluentAssertions;
using Xunit;
using Zs.Common.Extensions;

namespace Zs.Common.UnitTests;

public sealed class LongExtensionsTests
{
    [Theory]
    [InlineData(1, "1 Byte")]
    [InlineData(1020, "1020 Bytes")]
    [InlineData(1025, "1 KB")]
    [InlineData(2000000, "1.91 MB")]
    [InlineData(3000000000, "2.79 GB")]
    [InlineData(4000000000000, "3.64 TB")]
    public void BytesAmountToSizeString_ShouldReturn_ExpectedValue(long bytesAmount, string expectedValue)
    {
        var size = bytesAmount.BytesAmountToSizeString();

        size.Should().Be(expectedValue);
    }

    [Fact]
    public void BytesAmountToSizeString_ShouldThrow_IndexOutOfRangeException_When_BytesAmountIsZero()
    {
        // БАГ: Math.Log(0) == -Infinity; в .NET 9+ (int)(-Infinity) == int.MinValue,
        // дальше units[num] — IndexOutOfRangeException.
        var act = () => 0L.BytesAmountToSizeString();

        act.Should().Throw<IndexOutOfRangeException>();
    }

    [Theory]
    [InlineData(-1L, "-1 Bytes")]
    [InlineData(-1024L, "-1024 Bytes")]
    public void BytesAmountToSizeString_ShouldReturnNegativeValue_When_BytesAmountIsNegative(long bytesAmount, string expectedValue)
    {
        // БАГ/особенность: Math.Log(отрицательного) == NaN, а (int)NaN == 0,
        // поэтому отрицательные значения возвращаются как есть с единицей "Bytes".
        var size = bytesAmount.BytesAmountToSizeString();

        size.Should().Be(expectedValue);
    }

    [Fact]
    public void BytesAmountToSizeString_ShouldThrow_IndexOutOfRangeException_When_BytesAmountIsPetabytes()
    {
        // Единиц измерения заканчивается на TB: индекс 5 выходит за границы массива.
        var petabytes = 1024L * 1024 * 1024 * 1024 * 1024;

        var act = () => petabytes.BytesAmountToSizeString();

        act.Should().Throw<IndexOutOfRangeException>();
    }
}
