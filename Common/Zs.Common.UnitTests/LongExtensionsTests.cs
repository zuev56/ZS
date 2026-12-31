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

    [Fact(Skip = "БАГ: BytesAmountToSizeString(0) бросает IndexOutOfRangeException вместо валидации")]
    public void BytesAmountToSizeString_ShouldThrowArgumentException_When_BytesAmountIsZero()
    {
        // БАГ: Math.Log(0) == -Infinity; в .NET 9+ (int)(-Infinity) == int.MinValue,
        // дальше units[num] — внутреннее IndexOutOfRangeException просачивается наружу.
        // Ожидаемое исправление: валидация bytesAmount > 0 с ArgumentException/ArgumentOutOfRangeException
        // (либо корректная ветка для 0 → "0 Bytes").
        var act = () => 0L.BytesAmountToSizeString();

        act.Should().Throw<ArgumentException>();
    }

    [Theory(Skip = "БАГ: отрицательные значения возвращаются как строки без ошибки")]
    [InlineData(-1L)]
    [InlineData(-1024L)]
    public void BytesAmountToSizeString_ShouldThrow_When_BytesAmountIsNegative(long bytesAmount)
    {
        // БАГ: Math.Log(отрицательного) == NaN, а (int)NaN == 0, поэтому
        // отрицательные значения молча форматируются как "-1 Bytes"/"-1024 Bytes"
        // вместо ошибки. Ожидаемое исправление: валидация bytesAmount >= 0.
        var act = () => bytesAmount.BytesAmountToSizeString();

        act.Should().Throw<ArgumentException>();
    }

    [Fact(Skip = "БАГ: значения ≥ 1 ПБ бросают IndexOutOfRangeException вместо валидации")]
    public void BytesAmountToSizeString_ShouldThrowArgumentOutOfRange_When_BytesAmountIsPetabytes()
    {
        // БАГ: единиц измерения заканчивается на TB, индекс 5 выходит за границы
        // массива — внутреннее исключение просачивается наружу.
        // Ожидаемое исправление: добавить "PB" в units или валидировать диапазон.
        var petabytes = 1024L * 1024 * 1024 * 1024 * 1024;

        var act = () => petabytes.BytesAmountToSizeString();

        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
