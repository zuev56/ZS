using System;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Xunit;
using Zs.VkActivity.Data;

namespace Zs.VkActivity.Worker.UnitTests.Data;

/// <summary>
/// Unit-тесты <see cref="VkActivityContextFactory"/>.
/// </summary>
public sealed class VkActivityContextFactoryTests
{
    [Fact]
    public void Constructor_ShouldThrow_When_OptionsIsNull()
    {
        var act = () => new VkActivityContextFactory((DbContextOptions<VkActivityContext>)null!);

        act.Should().Throw<ArgumentNullException>().WithParameterName("options");
    }

    [Fact]
    public void CreateDbContext_ShouldReturnContext_When_OptionsProvided()
    {
        var options = new DbContextOptionsBuilder<VkActivityContext>()
            .UseInMemoryDatabase($"VkActivityContextFactoryTests_{Guid.NewGuid()}")
            .Options;
        var factory = new VkActivityContextFactory(options);

        using var context = factory.CreateDbContext();

        context.Should().NotBeNull();
        context.VkUsers.Should().NotBeNull();
        context.VkActivityLog.Should().NotBeNull();
    }
}