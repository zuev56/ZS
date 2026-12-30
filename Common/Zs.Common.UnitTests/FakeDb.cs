using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Data;
using System.Data.Common;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Zs.Common.UnitTests;

/// <summary>
/// Глобальная настройка поведения фейковых ADO-объектов
/// (команда создаётся внутри DbClientBase через new(), внедрение невозможно).
/// </summary>
public static class FakeDbSetup
{
    public static List<string> Columns { get; } = new();
    public static List<Dictionary<string, object?>> Rows { get; } = new();
    public static Exception? ExecuteReaderException { get; set; }
    public static string? SetConnectionString { get; set; }
    public static bool IsClosed { get; set; }

    public static void Reset()
    {
        Columns.Clear();
        Rows.Clear();
        ExecuteReaderException = null;
        SetConnectionString = null;
        IsClosed = false;
    }

    /// <summary>
    /// Настраивает результат: имена колонок и строки значений (null означает DBNull).
    /// </summary>
    public static void SetupRows(IReadOnlyList<string> columns, params object?[][] rows)
    {
        Reset();

        Columns.AddRange(columns);

        foreach (var values in rows)
        {
            var row = new Dictionary<string, object?>();
            for (var i = 0; i < columns.Count; i++)
            {
                row[columns[i]] = i < values.Length ? values[i] : null;
            }

            Rows.Add(row);
        }
    }
}

public abstract class FakeDbConnectionBase : DbConnection
{
    private string _connectionString = string.Empty;
    private ConnectionState _state = ConnectionState.Closed;

    public override string ConnectionString
    {
        get => _connectionString;
        set
        {
            _connectionString = value;
            FakeDbSetup.SetConnectionString = value;
        }
    }

    public override string Database => "FakeDb";
    public override string DataSource => "FakeDataSource";
    public override string ServerVersion => "1.0";
    public override ConnectionState State => _state;

    public override void ChangeDatabase(string databaseName) { }

    public override void Open() => _state = ConnectionState.Open;

    public override Task OpenAsync(CancellationToken cancellationToken)
    {
        _state = ConnectionState.Open;
        return Task.CompletedTask;
    }

    public override void Close()
    {
        _state = ConnectionState.Closed;
        FakeDbSetup.IsClosed = true;
    }

    protected override void Dispose(bool disposing) { }
}

public sealed class FakeSqlConnection : FakeDbConnectionBase
{
    protected override DbCommand CreateDbCommand() => new FakeSqlCommand();

    protected override DbTransaction BeginDbTransaction(System.Data.IsolationLevel isolationLevel)
        => throw new NotSupportedException();
}

public abstract class FakeDbCommandBase : DbCommand
{
    private string _commandText = string.Empty;

    public override string CommandText
    {
        get => _commandText;
        set => _commandText = value;
    }

    public override int CommandTimeout { get; set; }
    public override CommandType CommandType { get; set; } = CommandType.Text;
    public override bool DesignTimeVisible { get; set; }
    public override UpdateRowSource UpdatedRowSource { get; set; }
    protected override DbConnection? DbConnection { get; set; }
    protected override DbParameterCollection DbParameterCollection => throw new NotSupportedException();
    protected override DbTransaction? DbTransaction { get; set; }

    public override void Cancel() { }

    public override int ExecuteNonQuery() => 0;

    public override object? ExecuteScalar() => null;

    public override void Prepare() { }

    protected override DbParameter CreateDbParameter() => throw new NotSupportedException();

    protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior)
        => CreateReader();

    protected override Task<DbDataReader> ExecuteDbDataReaderAsync(CommandBehavior behavior, CancellationToken cancellationToken)
        => Task.FromResult(CreateReader());

    private DbDataReader CreateReader()
    {
        if (FakeDbSetup.ExecuteReaderException is { } exception)
        {
            throw exception;
        }

        return new FakeDataReader(FakeDbSetup.Columns, FakeDbSetup.Rows);
    }
}

public sealed class FakeSqlCommand : FakeDbCommandBase
{
}

public sealed class FakeDbColumn : DbColumn
{
    public FakeDbColumn(string columnName, int columnOrdinal)
    {
        ColumnName = columnName;
        ColumnOrdinal = columnOrdinal;
        DataType = typeof(string);
        DataTypeName = "varchar";
        AllowDBNull = true;
    }
}

public sealed class FakeDataReader : DbDataReader
{
    private readonly IReadOnlyList<string> _columns;
    private readonly IReadOnlyList<Dictionary<string, object?>> _rows;
    private int _position = -1;

    public FakeDataReader(IReadOnlyList<string> columns, IReadOnlyList<Dictionary<string, object?>> rows)
    {
        _columns = columns;
        _rows = rows;
    }

    public override int FieldCount => _columns.Count;

    public override object this[int ordinal] => GetValue(ordinal);

    public override object this[string name] => GetValue(GetOrdinal(name));

    public override bool Read() => ++_position < _rows.Count;

    public override bool NextResult() => false;

    public override void Close() { }

    public override string GetName(int ordinal) => _columns[ordinal];

    public override int GetOrdinal(string name) => _columns.ToList().FindIndex(c => c == name);

    public override string GetDataTypeName(int ordinal) => "varchar";

    public override Type GetFieldType(int ordinal) => typeof(object);

    public override object GetValue(int ordinal)
    {
        var row = _rows[_position];
        return row.TryGetValue(_columns[ordinal], out var value) ? value ?? DBNull.Value : DBNull.Value;
    }

    public override int GetValues(object[] values)
    {
        for (var i = 0; i < Math.Min(values.Length, FieldCount); i++)
        {
            values[i] = GetValue(i);
        }

        return FieldCount;
    }

    public override bool IsDBNull(int ordinal) => GetValue(ordinal) is DBNull;

    public override Task<bool> IsDBNullAsync(int ordinal, CancellationToken cancellationToken)
        => Task.FromResult(IsDBNull(ordinal));

    public override Task<ReadOnlyCollection<DbColumn>> GetColumnSchemaAsync(CancellationToken cancellationToken)
        => Task.FromResult(new ReadOnlyCollection<DbColumn>(_columns
            .Select((name, index) => new FakeDbColumn(name, index))
            .Cast<DbColumn>()
            .ToArray()));

    public override DataTable? GetSchemaTable() => null;

    public override bool IsClosed => false;
    public override bool HasRows => _rows.Count > 0;
    public override int Depth => 0;
    public override int RecordsAffected => -1;

    public override IEnumerator GetEnumerator() => _rows.GetEnumerator();

    public override string GetString(int ordinal) => GetValue(ordinal)?.ToString() ?? string.Empty;
    public override bool GetBoolean(int ordinal) => Convert.ToBoolean(GetValue(ordinal));
    public override byte GetByte(int ordinal) => Convert.ToByte(GetValue(ordinal));
    public override char GetChar(int ordinal) => Convert.ToChar(GetValue(ordinal));
    public override DateTime GetDateTime(int ordinal) => Convert.ToDateTime(GetValue(ordinal));
    public override decimal GetDecimal(int ordinal) => Convert.ToDecimal(GetValue(ordinal));
    public override double GetDouble(int ordinal) => Convert.ToDouble(GetValue(ordinal));
    public override float GetFloat(int ordinal) => Convert.ToSingle(GetValue(ordinal));
    public override Guid GetGuid(int ordinal) => GetValue(ordinal) is Guid guid ? guid : Guid.Parse(GetValue(ordinal)?.ToString() ?? Guid.Empty.ToString());
    public override short GetInt16(int ordinal) => Convert.ToInt16(GetValue(ordinal));
    public override int GetInt32(int ordinal) => Convert.ToInt32(GetValue(ordinal));
    public override long GetInt64(int ordinal) => Convert.ToInt64(GetValue(ordinal));

    public override long GetBytes(int ordinal, long dataOffset, byte[]? buffer, int bufferOffset, int length)
        => throw new NotSupportedException();

    public override long GetChars(int ordinal, long dataOffset, char[]? buffer, int bufferOffset, int length)
        => throw new NotSupportedException();

    protected override void Dispose(bool disposing) { }
}
