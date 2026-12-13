namespace FinTrack.Tests.Messaging;

internal sealed class PostgresFactAttribute : FactAttribute
{
    public const string ConnectionVariable = "FINTRACK_WORKER_TEST_DATABASE";

    public PostgresFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(ConnectionVariable)))
            Skip = $"Set {ConnectionVariable} to an isolated, migrated PostgreSQL database.";
    }
}
