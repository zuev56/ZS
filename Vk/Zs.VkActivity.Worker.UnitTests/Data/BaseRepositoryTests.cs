using System;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Xunit;
using Zs.VkActivity.Data;
using Zs.VkActivity.Data.Models;
using Zs.VkActivity.Data.Repositories;

namespace Zs.VkActivity.Worker.UnitTests.Data;

/// <summary>
/// Unit-тесты базовой реализации репозитория <see cref="BaseRepository{TContext, TEntity}"/>
/// через конкретный <see cref="UsersRepository"/> (прямой конструктор базы — protected).
/// </summary>
public sealed class BaseRepositoryTests
{
    private static User CreateUser(int id)
        => new()
        {
            Id = id,
            FirstName = $"FirstName_{id}",
            LastName = $"LastName_{id}",
            RawData = $"{{\"id\":{id}}}",
            InsertDate = DateTime.UtcNow,
            UpdateDate = DateTime.UtcNow
        };

    private static UsersRepository CreateRepository()
    {
        var options = new DbContextOptionsBuilder<VkActivityContext>()
            .UseInMemoryDatabase($"BaseRepositoryTests_{Guid.NewGuid()}")
            .Options;

        return new UsersRepository(new VkActivityContextFactory(options));
    }

    [Fact]
    public async Task SaveAsync_ShouldSaveItemAndReturnTrue()
    {
        var repository = CreateRepository();

        var result = await repository.SaveAsync(CreateUser(1));

        result.Should().BeTrue();
        var savedUser = await repository.FindByIdAsync(1);
        savedUser.Should().NotBeNull();
    }

    [Fact]
    public async Task SaveAsync_ShouldThrow_When_ItemIsNull()
    {
        var repository = CreateRepository();

        var act = () => repository.SaveAsync(null!);

        await act.Should().ThrowAsync<ArgumentNullException>().WithParameterName("item");
    }

    [Fact]
    public async Task SaveRangeAsync_ShouldSaveAllItemsAndReturnTrue()
    {
        var repository = CreateRepository();

        var result = await repository.SaveRangeAsync(new[] { CreateUser(1), CreateUser(2), CreateUser(3) });

        result.Should().BeTrue();
        var savedUsers = await repository.FindAllIdsAsync();
        savedUsers.Should().BeEquivalentTo(new[] { 1, 2, 3 });
    }

    [Fact]
    public async Task SaveRangeAsync_ShouldThrow_When_ItemsIsNull()
    {
        var repository = CreateRepository();

        var act = () => repository.SaveRangeAsync(null!);

        await act.Should().ThrowAsync<ArgumentNullException>().WithParameterName("items");
    }

    [Fact]
    public void UpdateAsync_ShouldThrowNotImplemented()
    {
        // NotImplementedError — метод базового репозитория не реализован (заглушка интерфейса IBaseRepository)
        var repository = CreateRepository();

        Action act = () => repository.UpdateAsync(CreateUser(1), u => u.Id);

        act.Should().Throw<NotImplementedException>();
    }

    [Fact]
    public void UpdateRangeAsync_ShouldThrowNotImplemented()
    {
        var repository = CreateRepository();

        Action act = () => repository.UpdateRangeAsync(new[] { CreateUser(1) }, u => u.Id);

        act.Should().Throw<NotImplementedException>();
    }
}