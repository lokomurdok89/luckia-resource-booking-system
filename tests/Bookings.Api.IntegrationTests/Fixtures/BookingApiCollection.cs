using Xunit;

namespace Bookings.Api.IntegrationTests.Fixtures;

[CollectionDefinition(Name)]
public sealed class BookingApiCollection : ICollectionFixture<ApiFixture>
{
    internal const string Name = "Bookings API integration";
}
