using Npgsql;

namespace Zelar.Tests;

/// <summary>Um banco do PostgreSQL de desenvolvimento que existe só durante os testes.</summary>
public sealed class TestDatabase(string name) : IDisposable
{
    public string Name => name;

    public string ConnectionString { get; } = ConnectionTo(name);

    public static TestDatabase CopyOf(TestDatabase template)
    {
        var copy = new TestDatabase($"zelar_test_{Guid.NewGuid():N}");
        Execute($"""CREATE DATABASE "{copy.Name}" TEMPLATE "{template.Name}" """);
        return copy;
    }

    public void Dispose()
    {
        using (var connection = new NpgsqlConnection(ConnectionString))
        {
            NpgsqlConnection.ClearPool(connection);
        }

        Execute($"""DROP DATABASE IF EXISTS "{Name}" WITH (FORCE)""");
    }

    private static string ConnectionTo(string database) => new NpgsqlConnectionStringBuilder
    {
        Host = "127.0.0.1",
        Port = 5434,
        Username = "zelar",
        Password = "zelar_dev",
        Database = database,
    }.ConnectionString;

    private static void Execute(string command)
    {
        using var connection = new NpgsqlConnection($"{ConnectionTo("postgres")};Pooling=false");
        connection.Open();
        using var execute = new NpgsqlCommand(command, connection);
        execute.ExecuteNonQuery();
    }
}
