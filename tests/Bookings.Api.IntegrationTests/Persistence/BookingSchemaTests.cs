using Bookings.Api.IntegrationTests.Fixtures;
using Bookings.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Bookings.Api.IntegrationTests.Persistence;

[Collection(BookingApiCollection.Name)]
public sealed class BookingSchemaTests(ApiFixture factory)
{
    [Fact]
    public async Task Runtime_model_matches_the_committed_migration_snapshot()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<BookingsDbContext>();
        Assert.False(database.Database.HasPendingModelChanges());
    }
}
