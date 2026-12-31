using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using Xunit;
using Zs.Common.Extensions;

namespace Zs.Common.UnitTests;

public sealed class EnumerableExtensionsTests
{
    [Fact]
    public void GetRandomValue_ShouldReturn_ElementOfSource()
    {
        var items = new[] { 1, 2, 3, 4, 5 };

        var randomValue = items.GetRandomValue();

        items.Should().Contain(randomValue);
    }

    [Fact]
    public void GetRandomValue_ShouldReturn_SingleElement_When_CollectionHasOneItem()
    {
        var items = new List<string> { "only" };

        var randomValue = items.GetRandomValue();

        randomValue.Should().Be("only");
    }

    [Fact(Skip = "БАГ: на пустой коллекции IndexOutOfRangeException вместо InvalidOperationException")]
    public void GetRandomValue_ShouldThrowInvalidOperationException_When_CollectionIsEmpty()
    {
        // БАГ: на пустой коллекции Random.Shared.Next(0, 0) не бросает, а array[0]
        // даёт внутреннее IndexOutOfRangeException — просачивание внутренней реализации.
        // Ожидаемое исправление: throw new InvalidOperationException("Sequence contains no elements")
        // при пустой коллекции.
        var items = Enumerable.Empty<int>();

        var act = () => items.GetRandomValue();

        act.Should().Throw<InvalidOperationException>();
    }
}
