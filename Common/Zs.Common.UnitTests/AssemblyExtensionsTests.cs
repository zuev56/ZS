using System;
using System.Reflection;
using FluentAssertions;
using Xunit;
using Zs.Common.Extensions;

namespace Zs.Common.UnitTests;

public sealed class AssemblyExtensionsTests
{
    [Fact]
    public void ReadResource_ShouldReturn_ResourceContent()
    {
        var assembly = typeof(AssemblyExtensionsTests).Assembly;

        var content = assembly.ReadResource("SampleData.json");

        content.Should().NotBeNull();
        content!.Should().Contain("testKey");
    }

    [Fact]
    public void ReadResource_ShouldThrow_When_ResourceNotFound()
    {
        var assembly = typeof(AssemblyExtensionsTests).Assembly;

        var act = () => assembly.ReadResource("MissingResource.json");

        // Single бросает InvalidOperationException при отсутствии совпадений
        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void ReadResource_ShouldThrow_When_AssemblyIsNull()
    {
        Assembly? assembly = null;

        var act = () => assembly!.ReadResource("SampleData.json");

        act.Should().Throw<ArgumentNullException>();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void ReadResource_ShouldThrow_When_ResourceNameIsInvalid(string? resourceName)
    {
        var assembly = typeof(AssemblyExtensionsTests).Assembly;

        var act = () => assembly.ReadResource(resourceName!);

        act.Should().Throw<ArgumentException>();
    }
}
