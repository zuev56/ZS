using System;
using FluentAssertions;
using Xunit;
using Zs.VkActivity.Data.Models;

namespace Zs.VkActivity.Worker.UnitTests.Data;

/// <summary>
/// Unit-тесты модели <see cref="User"/> (GetFullName, Equals/GetHashCode).
/// </summary>
public sealed class UserModelTests
{
    private static User CreateUser(int id = 1, string firstName = "Ivan", string lastName = "Ivanov", string rawData = "{}")
        => new()
        {
            Id = id,
            FirstName = firstName,
            LastName = lastName,
            RawData = rawData,
            InsertDate = DateTime.UtcNow,
            UpdateDate = DateTime.UtcNow
        };

    [Fact]
    public void GetFullName_ShouldConcatenateFirstNameAndLastName()
    {
        var user = CreateUser(firstName: "Ivan", lastName: "Ivanov");

        user.GetFullName().Should().Be("Ivan Ivanov");
    }

    [Fact]
    public void Equals_ShouldReturnTrue_When_AllComparedFieldsMatch()
    {
        // Equals сравнивает Id, FirstName, LastName, RawData (но не InsertDate/UpdateDate/Status)
        var user1 = CreateUser();
        var user2 = CreateUser();

        user1.Equals(user2).Should().BeTrue();
        user1.Equals((object)user2).Should().BeTrue();
    }

    [Fact]
    public void Equals_ShouldReturnFalse_When_AnyComparedFieldDiffers()
    {
        var baseUser = CreateUser();

        CreateUser(id: 2).Equals(baseUser).Should().BeFalse("отличается Id");
        CreateUser(firstName: "Petr").Equals(baseUser).Should().BeFalse("отличается FirstName");
        CreateUser(lastName: "Petrov").Equals(baseUser).Should().BeFalse("отличается LastName");
        CreateUser(rawData: "{\"changed\":true}").Equals(baseUser).Should().BeFalse("отличается RawData");
    }

    [Fact]
    public void Equals_ShouldReturnFalse_When_OtherIsNull()
    {
        var user = CreateUser();

        user.Equals(null).Should().BeFalse();
        user.Equals((object?)null).Should().BeFalse();
    }

    [Fact]
    public void Equals_ShouldReturnFalse_When_OtherIsDifferentType()
    {
        var user = CreateUser();

        user.Equals("not a user").Should().BeFalse();
    }

    [Fact]
    public void GetHashCode_ShouldBeEqual_When_UsersAreEqual()
    {
        var user1 = CreateUser();
        var user2 = CreateUser();

        user1.GetHashCode().Should().Be(user2.GetHashCode());
    }

    [Fact]
    public void GetHashCode_ShouldDiffer_When_UsersAreNotEqual()
    {
        var user1 = CreateUser();
        var user2 = CreateUser(firstName: "Petr");

        user1.GetHashCode().Should().NotBe(user2.GetHashCode());
    }
}