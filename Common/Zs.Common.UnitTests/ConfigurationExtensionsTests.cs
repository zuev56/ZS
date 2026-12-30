using System;
using System.Collections.Generic;
using System.IO;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Xunit;
using Zs.Common.Extensions;

namespace Zs.Common.UnitTests;

public sealed class ConfigurationExtensionsTests
{
    [Fact]
    public void ContainsKey_ShouldReturnTrue_When_KeyExists()
    {
        var existingKey = "ExistingKey";
        var configurationSource = new Dictionary<string, string> { {existingKey, "SomeValue"} };
        var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(configurationSource)
                .Build();

        var contains = configuration.ContainsKey(existingKey);

        contains.Should().BeTrue();
    }

    [Fact]
    public void ContainsKey_ShouldReturnFalse_When_KeyDoesNotExist()
    {
        var emptyConfigurationSource = new Dictionary<string, string>();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(emptyConfigurationSource)
            .Build();

        var contains = configuration.ContainsKey("non-existent key");

        contains.Should().BeFalse();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void ContainsKey_ShouldThrow_When_KeyIsInvalid(string? key)
    {
        var configuration = new ConfigurationBuilder().Build();

        var act = () => configuration.ContainsKey(key!);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void TryLoadConfigurationJsonFromArguments_ShouldReturnFalse_When_ArgsAreNullOrEmpty()
    {
        var assembly = typeof(ConfigurationExtensionsTests).Assembly;

        new ConfigurationBuilder().TryLoadConfigurationJsonFromArguments(assembly, null).Should().BeFalse();
        new ConfigurationBuilder().TryLoadConfigurationJsonFromArguments(assembly, []).Should().BeFalse();
        new ConfigurationBuilder().TryLoadConfigurationJsonFromArguments(assembly, ["  ", ""]).Should().BeFalse();
    }

    [Fact]
    public void TryLoadConfigurationJsonFromArguments_ShouldReturnFalse_When_FileDoesNotExist()
    {
        var assembly = typeof(ConfigurationExtensionsTests).Assembly;
        var args = new[] { Path.Combine(Path.GetTempPath(), $"missing_{Guid.NewGuid():N}.json") };

        var loaded = new ConfigurationBuilder().TryLoadConfigurationJsonFromArguments(assembly, args);

        loaded.Should().BeFalse();
    }

    [Fact]
    public void TryLoadConfigurationJsonFromArguments_ShouldLoadJsonFile_When_FileSpecifiedInArgs()
    {
        var assembly = typeof(ConfigurationExtensionsTests).Assembly;
        var filePath = Path.Combine(Path.GetTempPath(), $"config_{Guid.NewGuid():N}.json");
        File.WriteAllText(filePath, """{"TestKey": "TestValue"}""");

        try
        {
            var builder = new ConfigurationBuilder();
            var loaded = builder.TryLoadConfigurationJsonFromArguments(assembly, [filePath]);

            loaded.Should().BeTrue();
            builder.Build()["TestKey"].Should().Be("TestValue");
        }
        finally
        {
            File.Delete(filePath);
        }
    }

    [Fact]
    public void TryLoadConfigurationJsonFromArguments_ShouldLoadAssemblyJson_When_DirectorySpecifiedInArgs()
    {
        // Метод ищет в каталоге файл {имяСборки}.json
        var assembly = typeof(ConfigurationExtensionsTests).Assembly;
        var assemblyName = assembly.GetName().Name!;
        var directory = Path.Combine(Path.GetTempPath(), $"configdir_{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        var filePath = Path.Combine(directory, $"{assemblyName}.json");
        File.WriteAllText(filePath, """{"TestKey": "DirectoryValue"}""");

        try
        {
            var builder = new ConfigurationBuilder();
            var loaded = builder.TryLoadConfigurationJsonFromArguments(assembly, [directory]);

            loaded.Should().BeTrue();
            builder.Build()["TestKey"].Should().Be("DirectoryValue");
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void TryLoadConfigurationJsonFromArguments_ShouldReturnFalse_When_ArgIsNonJsonFile()
    {
        var assembly = typeof(ConfigurationExtensionsTests).Assembly;
        var filePath = Path.Combine(Path.GetTempPath(), $"notes_{Guid.NewGuid():N}.txt");
        File.WriteAllText(filePath, "plain text");

        try
        {
            var loaded = new ConfigurationBuilder().TryLoadConfigurationJsonFromArguments(assembly, [filePath]);

            loaded.Should().BeFalse();
        }
        finally
        {
            File.Delete(filePath);
        }
    }

    [Fact]
    public void GetAppliedConfigurationFileNames_ShouldReturn_OnlyFileSources()
    {
        var tempFile = Path.Combine(Path.GetTempPath(), $"appsettings_{Guid.NewGuid():N}.json");
        File.WriteAllText(tempFile, "{}");

        try
        {
            var builder = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?> { ["Key"] = "Value" })
                .AddJsonFile(tempFile);

            var fileNames = builder.GetAppliedConfigurationFileNames();

            // FileConfigurationSource.ResolveFileProvider подменяет абсолютный
            // путь на имя файла, поэтому возвращается только имя.
            fileNames.Should().Equal(Path.GetFileName(tempFile));
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public void GetAppliedConfigurationFileNames_ShouldReturnEmpty_When_NoFileSources()
    {
        var builder = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>());

        var fileNames = builder.GetAppliedConfigurationFileNames();

        fileNames.Should().BeEmpty();
    }

    [Fact]
    public void ToFormattedString_ShouldShowKeysAndValues()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string>
            {
                ["Section:Name"] = "Value",
                ["Simple"] = "123",
            })
            .Build();

        var formatted = configuration.ToFormattedString();

        formatted.Should().Contain("Simple = 123");
        formatted.Should().Contain("Section");
        formatted.Should().Contain("Name = Value");
    }

    [Fact]
    public void ToFormattedString_ShouldMaskSecretValues()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string>
            {
                ["Password"] = "supersecret",
                ["ApiToken"] = "abc123",
                ["Regular"] = "visible",
            })
            .Build();

        var formatted = configuration.ToFormattedString();

        // Значения ключей, содержащих secret/key/token/password, заменяются на '*'
        // (длина со случайным отклонением, поэтому проверяем только маскировку).
        formatted.Should().NotContain("supersecret");
        formatted.Should().NotContain("abc123");
        formatted.Should().Contain("Regular = visible");
        formatted.Should().MatchRegex("(?m)^Password = \\*+$");
    }

    [Fact]
    public void ToFormattedString_ShouldMaskPasswordInConnectionString()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string>
            {
                ["ConnectionString"] = "Host=localhost;Password=pwd;Database=db",
            })
            .Build();

        var formatted = configuration.ToFormattedString();

        formatted.Should().NotContain("pwd");
        formatted.Should().MatchRegex("(?m)^ConnectionString = Host=localhost;Password=\\*+;Database=db$");
    }
}
