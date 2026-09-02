using Microsoft.EntityFrameworkCore;
using SaaSForge.Domain.Common;

namespace SaaSForge.Persistence.Contexts;

internal static class ModelConventions
{
    /// <summary>
    /// Declares every BaseEntity key as application-generated.
    /// </summary>
    /// <remarks>
    /// BaseEntity assigns <c>Id = Guid.NewGuid()</c> in its initializer, so a brand-new entity
    /// always arrives with its key already populated. Under the default "value generated on add"
    /// convention EF reads that populated key as evidence the row already exists, so adding a new
    /// child to a tracked parent's navigation collection — <c>user.RefreshTokens.Add(...)</c>,
    /// <c>user.UserRoles.Add(...)</c> — was tracked as <c>Modified</c> instead of <c>Added</c>.
    /// EF then issued an UPDATE against a row that does not exist, which affects zero rows and
    /// surfaces as a DbUpdateConcurrencyException (a 409 to the caller). That broke refresh-token
    /// rotation and role assignment outright.
    ///
    /// Declaring the keys as never-generated matches what the domain actually does and makes EF
    /// track those children as inserts. It changes no column definition: Guid keys were already
    /// created without a database-side default.
    /// </remarks>
    public static void UseApplicationGeneratedKeys(ModelBuilder modelBuilder)
    {
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            if (!typeof(BaseEntity).IsAssignableFrom(entityType.ClrType))
                continue;

            var idProperty = entityType.FindProperty(nameof(BaseEntity.Id));
            if (idProperty is not null)
                idProperty.ValueGenerated = Microsoft.EntityFrameworkCore.Metadata.ValueGenerated.Never;
        }
    }
}
