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

    [Fact]
    public void GetRandomValue_ShouldThrow_When_CollectionIsEmpty()
    {
        var items = Enumerable.Empty<int>();

        var act = () => items.GetRandomValue();

        // Random.Shared.Next(0, 0) бросает ArgumentOutOfRangeException,
        // но на пустом массиве раньше срабатывает array[randomIndex] — IndexOutOfRangeException.
        act.Should().Throw<IndexOutOfRangeException>();
    }
}
