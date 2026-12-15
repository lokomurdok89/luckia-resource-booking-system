using System.Data;
using Npgsql;

namespace Bookings.Notifications.Worker;

internal sealed record Notification(Guid EventId, Guid BookingId, string Kind, string CorrelationId);

internal sealed class NotificationStore(NpgsqlDataSource source, TimeProvider clock)
{
    public async Task InitializeAsync(CancellationToken ct)
    {
        await using var command = source.CreateCommand("""
            CREATE SCHEMA IF NOT EXISTS notifications;
            CREATE TABLE IF NOT EXISTS notifications.messages (
                event_id uuid PRIMARY KEY,
                booking_id uuid NOT NULL,
                kind text NOT NULL,
                correlation_id text NOT NULL,
                received_at_utc timestamptz NOT NULL
            );
            """);
        await command.ExecuteNonQueryAsync(ct);
    }

    public async Task<bool> InsertAsync(Notification notification, CancellationToken ct)
    {
        const string sql = """
            INSERT INTO notifications.messages (event_id, booking_id, kind, correlation_id, received_at_utc)
            VALUES ($1, $2, $3, $4, $5)
            ON CONFLICT (event_id) DO NOTHING
            """;

        await using var command = source.CreateCommand(sql);
        command.Parameters.Add(new NpgsqlParameter<Guid> { TypedValue = notification.EventId });
        command.Parameters.Add(new NpgsqlParameter<Guid> { TypedValue = notification.BookingId });
        command.Parameters.Add(new NpgsqlParameter<string> { TypedValue = notification.Kind });
        command.Parameters.Add(new NpgsqlParameter<string> { TypedValue = notification.CorrelationId });
        command.Parameters.Add(new NpgsqlParameter<DateTimeOffset>
        {
            TypedValue = clock.GetUtcNow(),
            DbType = DbType.DateTimeOffset
        });
        return await command.ExecuteNonQueryAsync(ct) == 1;
    }
}
