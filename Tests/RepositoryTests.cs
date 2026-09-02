using Microsoft.EntityFrameworkCore;
using SaaSForge.Domain.Entities.Tenant;
using SaaSForge.Tests.Support;
using Xunit;

namespace SaaSForge.Tests;

public class RepositoryTests : IDisposable
{
    private readonly TenantDatabaseFixture _fixture = new();

    [Fact]
    public async Task GetByIdAsync_does_not_return_a_soft_deleted_entity()
    {
        Guid userId;

        await using (var ctx = _fixture.CreateContext())
        {
            var uow = _fixture.CreateUnitOfWork(ctx);
            var user = User.Create("gone@acme.test", "hash", "Gone", "User", _fixture.TenantService.TenantId!.Value);
            await uow.Users.AddAsync(user);
            await uow.SaveChangesAsync();
            userId = user.Id;

            await uow.Users.DeleteAsync(user);
            await uow.SaveChangesAsync();
        }

        await using (var ctx = _fixture.CreateContext())
        {
            var uow = _fixture.CreateUnitOfWork(ctx);

            // FindAsync bypasses global query filters; the repository must not.
            Assert.Null(await uow.Users.GetByIdAsync(userId));

            var raw = await ctx.Users.IgnoreQueryFilters().SingleAsync(u => u.Id == userId);
            Assert.True(raw.IsDeleted);
        }
    }

    [Fact]
    public async Task EmailExistsAsync_still_reports_the_email_of_a_soft_deleted_user()
    {
        await using (var ctx = _fixture.CreateContext())
        {
            var uow = _fixture.CreateUnitOfWork(ctx);
            var user = User.Create("taken@acme.test", "hash", "Taken", "User", _fixture.TenantService.TenantId!.Value);
            await uow.Users.AddAsync(user);
            await uow.SaveChangesAsync();
            await uow.Users.DeleteAsync(user);
            await uow.SaveChangesAsync();
        }

        await using (var ctx = _fixture.CreateContext())
        {
            var uow = _fixture.CreateUnitOfWork(ctx);

            // The unique index covers deleted rows, so reporting the email as free would turn a
            // legitimate 409 into a 500 on insert.
            Assert.True(await uow.Users.EmailExistsAsync("taken@acme.test"));
            Assert.Null(await uow.Users.GetByEmailAsync("taken@acme.test"));
        }
    }

    [Fact]
    public async Task UpdateAsync_on_a_tracked_graph_only_marks_the_entity_that_actually_changed()
    {
        Guid userId;

        await using (var seed = _fixture.CreateContext())
        {
            var uow = _fixture.CreateUnitOfWork(seed);
            var role = await seed.Roles.FirstAsync(r => r.Name == "User");
            var user = User.Create("graph@acme.test", "hash", "Graph", "User", _fixture.TenantService.TenantId!.Value);
            user.UserRoles.Add(new UserRole { UserId = user.Id, RoleId = role.Id });
            await uow.Users.AddAsync(user);
            await uow.SaveChangesAsync();
            userId = user.Id;
        }

        await using var ctx = _fixture.CreateContext();
        var unitOfWork = _fixture.CreateUnitOfWork(ctx);

        var loaded = await unitOfWork.Users.GetWithRolesAndPermissionsAsync(userId);
        loaded!.FirstName = "Renamed";
        await unitOfWork.Users.UpdateAsync(loaded);

        var modified = ctx.ChangeTracker.Entries()
            .Where(e => e.State == EntityState.Modified)
            .Select(e => e.Entity.GetType().Name)
            .ToList();

        // DbSet.Update would have marked the whole loaded graph — roles, permissions and all —
        // as modified, rewriting unrelated rows on every user edit.
        Assert.Equal(["User"], modified);

        var changedProperties = ctx.Entry(loaded).Properties
            .Where(p => p.IsModified)
            .Select(p => p.Metadata.Name)
            .ToList();

        Assert.Contains(nameof(User.FirstName), changedProperties);
        Assert.DoesNotContain(nameof(User.PasswordHash), changedProperties);
        Assert.DoesNotContain(nameof(User.Email), changedProperties);
    }

    public void Dispose() => _fixture.Dispose();
}
